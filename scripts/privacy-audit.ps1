# Privacy gate adapted from the series' Mwah implementation (2026-10-08).
# Independent checks: tracked text/names, messages/tags and identities,
# reachable historical text (-FullHistory), binary metadata, runtime anonymity.
# Full history runs automatically in pre-push and CI. -PrePush adds optional
# release-oriented mechanical checks; ordinary version-branch pushes use the hook.
# Repository-specific accepted history debt is the exact blob+path+pattern
# tuples in scripts/privacy-history-exceptions.json. Filename-only matches
# are not exceptions. Current-tree text stays fully scanned. Never copy
# another repository's exemptions or treat findings as rewrite authorization.
# -Staged and -CandidateList select public Markdown only; the existing audit
# and its historical vectors keep their original inputs in all other modes.
[CmdletBinding(DefaultParameterSetName = 'Worktree')]
param(
    [Parameter(ParameterSetName = 'Worktree')][switch]$FullHistory,
    [Parameter(ParameterSetName = 'Worktree')][switch]$PrePush,
    [Parameter(Mandatory, ParameterSetName = 'Index')][switch]$Staged,
    [Parameter(Mandatory, ParameterSetName = 'Candidates')][Alias('candidate-list')][string]$CandidateList
)

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Use pwsh 7+.' }
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
if ($CandidateList) { $CandidateList = $PSCmdlet.GetUnresolvedProviderPathFromPSPath($CandidateList) }
Push-Location $root
try {
    $newLine = [Environment]::NewLine
    $failures = New-Object 'System.Collections.Generic.List[string]'
    $knownHits = New-Object 'System.Collections.Generic.List[string]'

    function Add-Failure([string]$What, [string]$Detail) {
        $script:failures.Add(($What + $newLine + $Detail))
    }

    function Add-KnownHit([string]$Detail) {
        $script:knownHits.Add($Detail)
    }

    # 原生命令的 stderr 在某些宿主下会变成终止性错误；判定只依赖 $LASTEXITCODE，故调用期间降级 EAP。
    function Invoke-Git {
        param([string[]]$Arguments)
        $previous = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            $lines = @(& git @Arguments 2>$null)
            $code = $LASTEXITCODE
        }
        finally {
            $ErrorActionPreference = $previous
        }
        return [pscustomobject]@{ ExitCode = $code; Lines = @($lines | ForEach-Object { [string]$_ }) }
    }

    # 逗号包裹：PowerShell 函数返回会解包数组，1 元素/0 元素时调用方 .Count 会在 StrictMode 下炸。
    function Select-Unique([string[]]$Values) {
        return ,@($Values | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Sort-Object -Unique)
    }

    # 绝对路径（2026-10-05 校准放宽）：旧形钉死 (Users|WorkSpace)，看不见其它盘符目录
    # （游戏安装目录、Steam 库）、UNC 与 /home/。现在扫"任意盘符 + 分隔符"，守卫字符要求
    # 盘符前不是字母数字/斜杠/冒号/反斜杠，挡掉 URL scheme 尾部字母的误报。两方言各一份：
    # git grep 走 POSIX ERE（无 lookbehind，用负向类；git 自带引擎不认嵌套 [:space:]
    # 写法，实测 128），PowerShell 侧（vector2/vector4）走 .NET 负向断言。{1,2} 保留：
    # 历史 blob 实测存在 JSON 双反斜杠形态（转义在冒号之后，两份都盖得住）。
    $pathPattern = '(^|[^A-Za-z0-9/:\\])[A-Za-z]:[\\/]{1,2}'
    $pathPatternNet = '(?<![A-Za-z0-9/:\\])[A-Za-z]:[\\/]{1,2}'
    # UNC 与 /home/ 用拼接构造：脚本源码里不得出现它们匹配的目标串（校准实锤：字面量形态
    # 的 UNC 模式让 vector1 逮住脚本自己；私钥标记同理，见下）。
    $bs = [string][char]92
    # A negative punctuation class accepts Unicode host/share names even when
    # Git's POSIX alnum class is ASCII-only. Exclude regex delimiters so source
    # patterns are not classified as network paths.
    $uncComponent = '[^][(){}[:space:]' + ($bs * 2) + '/"''|<>?*:;=,+]+'
    $uncPattern = '(' + ($bs * 4) + $uncComponent + '[' + $bs + '/]' + $uncComponent + '|' + ($bs * 4) + '[?.]' + ($bs * 2) + '(UNC' + ($bs * 2) + '|[A-Za-z]:))'
    $posixHomePattern = '(^|[^A-Za-z0-9/:])' + '/ho' + 'me/[A-Za-z0-9._-]+'
    # 私钥标记由拼接构造，本脚本才不会在 vector1 里命中自己。
    $credPatterns = [ordered]@{
        'github-classic-pat'  = 'ghp_[A-Za-z0-9]{36}'
        'github-fine-grained' = 'github_pat_[A-Za-z0-9_]{20,}'
        'openai-style-key'    = 'sk-[A-Za-z0-9]{20,}'
        'aws-access-key'      = 'AKIA[0-9A-Z]{16}'
        'private-key-block'   = ('-----' + 'BEGIN ([A-Z0-9]+ )*PRIVATE KEY-----')
    }
    # 内容里的真实邮箱也是个人面（身份向量只管 author/committer，管不到 About.xml 写死邮箱）。
    # 白名单：GitHub noreply 与 RFC 2606 example 域。
    $emailPattern = '[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}'
    $emailAllowlist = 'users\.noreply\.github\.com|noreply@github\.com|example\.com|example\.net|example\.org'
    $publishedFileIdValuePattern = '<PublishedFileId>[0-9]+'

    # 二进制面（校准盲区 1）：git grep -I 永远跳过二进制，而 PNG 的 XMP/tEXt 与 DLL 的
    # 嵌入字符串正是实测有货的位置（ModIcon.png 内 Affinity Photo XMP 块由 -FullHistory
    # 之外的手工校准首次发现）。vector4 直接按字节扫 tracked 二进制，并报出可读元数据
    # 字段仍供人工过目；图片像素（含截图可见内容）不再要求隐私人审，其他隐私门不变。
    $binaryExtPattern = '\.(dll|png|jpg|jpeg|gif|tga|bmp|zip|pdb|ttf|otf|mp3|ogg|wav)$'

    # Exact blob+path+pattern only, with case-sensitive literal equality.
    $ledgerPath = Join-Path $PSScriptRoot 'privacy-history-exceptions.json'
    $knownHistoryDebt = @()
    if (Test-Path -LiteralPath $ledgerPath) {
        $ledger = $null
        try {
            $ledger = Get-Content -LiteralPath $ledgerPath -Raw -Encoding utf8 | ConvertFrom-Json
        }
        catch {
            Add-Failure 'history-exception ledger cannot be parsed' $ledgerPath
        }
        if ($null -ne $ledger) {
            $exceptionsProp = $ledger.PSObject.Properties['exceptions']
            if (-not $exceptionsProp -or $null -eq $exceptionsProp.Value) {
                Add-Failure 'history-exception ledger is missing exceptions' $ledgerPath
            }
            else {
                $knownHistoryDebt = @($exceptionsProp.Value)
                foreach ($entry in $knownHistoryDebt) {
                    $props = $entry.PSObject.Properties
                    $entryBlob = if ($props['blob']) { [string]$props['blob'].Value } else { '' }
                    $entryPath2 = if ($props['path']) { [string]$props['path'].Value } else { '' }
                    $entryPattern = if ($props['pattern']) { [string]$props['pattern'].Value } else { '' }
                    if ([string]::IsNullOrWhiteSpace($entryBlob) -or
                        [string]::IsNullOrWhiteSpace($entryPath2) -or
                        [string]::IsNullOrWhiteSpace($entryPattern)) {
                        Add-Failure 'history-exception ledger row is missing blob, path or pattern' ''
                    }
                }
            }
        }
    }

    function Test-KnownHistoryDebt([string]$PatternLabel, [string]$RepoPath, [string]$BlobId) {
        # Git paths are exact identities: case-sensitive literal equality for
        # path, pattern and blob. No normalization may make a distinct Git
        # filename equivalent to a ledger entry.
        foreach ($entry in $script:knownHistoryDebt) {
            $props = $entry.PSObject.Properties
            $entryBlob = if ($props['blob']) { [string]$props['blob'].Value } else { '' }
            $entryPath = if ($props['path']) { [string]$props['path'].Value } else { '' }
            $entryPattern = if ($props['pattern']) { [string]$props['pattern'].Value } else { '' }
            if ($entryPattern -ceq $PatternLabel -and $entryPath -ceq $RepoPath -and $entryBlob -ceq $BlobId) {
                return $true
            }
        }
        return $false
    }

    # Expand only block-prefix tabs so removing list columns preserves the
    # unused spaces of a split tab and leaves the Markdown content unchanged.
    function Expand-BlockTabs([string]$Line) {
        if (!$Line.Contains("`t")) { return $Line }
        $prefix = [regex]::Match($Line, '^[ \t>]*(?:(?:[-+*]|[0-9]{1,9}[.)])[ \t]+)?').Value
        $expanded = [Text.StringBuilder]::new()
        foreach ($ch in $prefix.ToCharArray()) {
            if ($ch -eq [char]9) { [void]$expanded.Append([char]' ', (4 - $expanded.Length % 4)) }
            else { [void]$expanded.Append($ch) }
        }
        return $expanded.ToString() + $Line.Substring($prefix.Length)
    }

    # Scan prose paragraphs, preserving the length and kind of fence so sample
    # destinations inside code blocks and matching inline code spans stay inert.
    function Complete-ProseBlock([Collections.Generic.List[string]]$Lines) {
        ($Lines -join "`n") -creplace '(?<![\\`])(`+)(?!`)[\s\S]*?(?<!`)\1(?!`)', 'CODE'
        $Lines.Clear()
    }

    function Get-MarkdownProse([string]$Text) {
        $lines = [Collections.Generic.List[string]]::new()
        $fence = ''
        $quoteDepth = 0
        $listIndents = @(0)
        foreach ($raw in ($Text.Split([char]10) + @(''))) {
            $line = Expand-BlockTabs $raw
            $prefix = [regex]::Match($line, '^(?: {0,3}> ?)+').Value
            $depth = $prefix.Split([char]'>').Length - 1
            $line = $line.Substring($prefix.Length)
            $listIndent = $listIndents[-1]
            $inItem = !$line.Trim() -or $line.StartsWith(' ' * $listIndent)
            if ($fence -and $depth -ge $quoteDepth -and $inItem) {
                $content = $line.Substring([Math]::Min($line.Length, $listIndent))
                $close = [regex]::Match($content, '^ {0,3}(`+|~+)[ \t]*$')
                if ($depth -eq $quoteDepth -and $close.Groups[1].Value.StartsWith($fence)) { $fence = '' }
                continue
            }
            $fence = ''
            $leftItem = !$inItem -and $depth -eq $quoteDepth
            if ($depth -ne $quoteDepth) { $listIndents = @(0) }
            elseif ($leftItem) { $listIndents = @($listIndents.Where({ $line.StartsWith(' ' * $_) })) }
            $listIndent = $listIndents[-1]
            $quoteDepth = $depth
            $line = $line.Substring([Math]::Min($line.Length, $listIndent))
            if (!$lines.Count -and $line.StartsWith('    ')) { continue }
            $divider = $line -match '^ {0,3}(?:(?:\*[ \t]*){3,}|(?:_[ \t]*){3,}|(?:-[ \t]*){3,})$'
            $item = [regex]::Match($line, '^ {0,3}(?:[-+*]|([0-9]{1,9})[.)])(?: {1,4}(?=\S)| |$)')
            if (!$divider -and $item.Success) {
                $rest = $line.Substring($item.Length)
                $canInterrupt = (!$item.Groups[1].Success -or [int]$item.Groups[1].Value -eq 1) -and $rest.Trim()
                if (!$lines.Count -or $leftItem -or $canInterrupt) {
                    if ($lines.Count) { Complete-ProseBlock $lines }
                    $listIndents += ($listIndent + $item.Length); $line = $rest
                    if ($line.StartsWith('    ')) { continue }
                }
            }
            $marker = [regex]::Match($line, '^ {0,3}(`{3,}|~{3,})(.*)$')
            $run = $marker.Groups[1].Value
            $info = $marker.Groups[2].Value
            if ($run -and !($run.StartsWith('`') -and $info.Contains('`'))) { $fence = $run }
            if (!$fence -and $line.Trim()) { $lines.Add($line) }
            if ($lines.Count -and ($fence -or $divider -or !$line.Trim() -or $line -match '^ {0,3}(?:#{1,6}(?:\s|$)|(?:=+|-+)[ \t]*$)')) {
                Complete-ProseBlock $lines
            }
        }
    }

    function Get-LinkDestination([string]$Tail, [bool]$Inline) {
        $text = $Tail.TrimStart()
        $angle = $text.StartsWith('<')
        $start = [int]$angle
        $depth = 0
        for ($i = $start; $i -lt $text.Length; $i++) {
            $c = $text[$i]
            if ($c -eq '\' -and $i + 1 -lt $text.Length -and $text[$i + 1] -match '[!-/:-@\[-`{-~]') { $i++; continue }
            if ($angle) {
                if ($c -eq '>') { break }
                if ($c -eq '<' -or $c -eq [char]10) { return }
            } else {
                if ([char]::IsWhiteSpace($c) -or ($c -eq ')' -and !$depth)) { break }
                if ($c -eq '(') { $depth++ }
                if ($c -eq ')') { $depth-- }
            }
        }
        if ($depth -or ($angle -and $i -eq $text.Length)) { return }
        $rest = $text.Substring($i + $start)
        if ($Inline -and $rest -notmatch '^(?:\s+(?:"(?:\\.|[^"\\])*"|''(?:\\.|[^''\\])*''|\((?:\\.|[^)\\])*\)))?\s*\)') { return }
        ConvertFrom-DocDestination $text.Substring($start, $i - $start)
    }

    # WHATWG entities.json (https://html.spec.whatwg.org/entities.json), semicolon-terminated names only.
    # Same generated data in both standalone runtimes: hex scalar(s) = case-sensitive aliases.
    function Get-HtmlNamedReferences {
        $data = @'
9=Tab a=NewLine 21=excl 22=QUOT,quot 23=num 24=dollar 25=percnt 26=AMP,amp 27=apos 28=lpar 29=rpar 2a=ast,midast
2b=plus 2c=comma 2e=period 2f=sol 3a=colon 3b=semi 3c=LT,lt 3c+20d2=nvlt 3d=equals 3d+20e5=bne 3e=GT,gt 3e+20d2=nvgt
3f=quest 40=commat 5b=lbrack,lsqb 5c=bsol 5d=rbrack,rsqb 5e=Hat 5f=UnderBar,lowbar 60=DiacriticalGrave,grave
66+6a=fjlig 7b=lbrace,lcub 7c=VerticalLine,verbar,vert 7d=rbrace,rcub a0=NonBreakingSpace,nbsp a1=iexcl a2=cent
a3=pound a4=curren a5=yen a6=brvbar a7=sect a8=Dot,DoubleDot,die,uml a9=COPY,copy aa=ordf ab=laquo ac=not ad=shy
ae=REG,circledR,reg af=macr,strns b0=deg b1=PlusMinus,plusmn,pm b2=sup2 b3=sup3 b4=DiacriticalAcute,acute b5=micro
b6=para b7=CenterDot,centerdot,middot b8=Cedilla,cedil b9=sup1 ba=ordm bb=raquo bc=frac14 bd=frac12,half be=frac34
bf=iquest c0=Agrave c1=Aacute c2=Acirc c3=Atilde c4=Auml c5=Aring,angst c6=AElig c7=Ccedil c8=Egrave c9=Eacute
ca=Ecirc cb=Euml cc=Igrave cd=Iacute ce=Icirc cf=Iuml d0=ETH d1=Ntilde d2=Ograve d3=Oacute d4=Ocirc d5=Otilde d6=Ouml
d7=times d8=Oslash d9=Ugrave da=Uacute db=Ucirc dc=Uuml dd=Yacute de=THORN df=szlig e0=agrave e1=aacute e2=acirc
e3=atilde e4=auml e5=aring e6=aelig e7=ccedil e8=egrave e9=eacute ea=ecirc eb=euml ec=igrave ed=iacute ee=icirc
ef=iuml f0=eth f1=ntilde f2=ograve f3=oacute f4=ocirc f5=otilde f6=ouml f7=div,divide f8=oslash f9=ugrave fa=uacute
fb=ucirc fc=uuml fd=yacute fe=thorn ff=yuml 100=Amacr 101=amacr 102=Abreve 103=abreve 104=Aogon 105=aogon 106=Cacute
107=cacute 108=Ccirc 109=ccirc 10a=Cdot 10b=cdot 10c=Ccaron 10d=ccaron 10e=Dcaron 10f=dcaron 110=Dstrok 111=dstrok
112=Emacr 113=emacr 116=Edot 117=edot 118=Eogon 119=eogon 11a=Ecaron 11b=ecaron 11c=Gcirc 11d=gcirc 11e=Gbreve
11f=gbreve 120=Gdot 121=gdot 122=Gcedil 124=Hcirc 125=hcirc 126=Hstrok 127=hstrok 128=Itilde 129=itilde 12a=Imacr
12b=imacr 12e=Iogon 12f=iogon 130=Idot 131=imath,inodot 132=IJlig 133=ijlig 134=Jcirc 135=jcirc 136=Kcedil 137=kcedil
138=kgreen 139=Lacute 13a=lacute 13b=Lcedil 13c=lcedil 13d=Lcaron 13e=lcaron 13f=Lmidot 140=lmidot 141=Lstrok
142=lstrok 143=Nacute 144=nacute 145=Ncedil 146=ncedil 147=Ncaron 148=ncaron 149=napos 14a=ENG 14b=eng 14c=Omacr
14d=omacr 150=Odblac 151=odblac 152=OElig 153=oelig 154=Racute 155=racute 156=Rcedil 157=rcedil 158=Rcaron 159=rcaron
15a=Sacute 15b=sacute 15c=Scirc 15d=scirc 15e=Scedil 15f=scedil 160=Scaron 161=scaron 162=Tcedil 163=tcedil
164=Tcaron 165=tcaron 166=Tstrok 167=tstrok 168=Utilde 169=utilde 16a=Umacr 16b=umacr 16c=Ubreve 16d=ubreve 16e=Uring
16f=uring 170=Udblac 171=udblac 172=Uogon 173=uogon 174=Wcirc 175=wcirc 176=Ycirc 177=ycirc 178=Yuml 179=Zacute
17a=zacute 17b=Zdot 17c=zdot 17d=Zcaron 17e=zcaron 192=fnof 1b5=imped 1f5=gacute 237=jmath 2c6=circ 2c7=Hacek,caron
2d8=Breve,breve 2d9=DiacriticalDot,dot 2da=ring 2db=ogon 2dc=DiacriticalTilde,tilde 2dd=DiacriticalDoubleAcute,dblac
311=DownBreve 391=Alpha 392=Beta 393=Gamma 394=Delta 395=Epsilon 396=Zeta 397=Eta 398=Theta 399=Iota 39a=Kappa
39b=Lambda 39c=Mu 39d=Nu 39e=Xi 39f=Omicron 3a0=Pi 3a1=Rho 3a3=Sigma 3a4=Tau 3a5=Upsilon 3a6=Phi 3a7=Chi 3a8=Psi
3a9=Omega,ohm 3b1=alpha 3b2=beta 3b3=gamma 3b4=delta 3b5=epsi,epsilon 3b6=zeta 3b7=eta 3b8=theta 3b9=iota 3ba=kappa
3bb=lambda 3bc=mu 3bd=nu 3be=xi 3bf=omicron 3c0=pi 3c1=rho 3c2=sigmaf,sigmav,varsigma 3c3=sigma 3c4=tau
3c5=upsi,upsilon 3c6=phi 3c7=chi 3c8=psi 3c9=omega 3d1=thetasym,thetav,vartheta 3d2=Upsi,upsih
3d5=phiv,straightphi,varphi 3d6=piv,varpi 3dc=Gammad 3dd=digamma,gammad 3f0=kappav,varkappa 3f1=rhov,varrho
3f5=epsiv,straightepsilon,varepsilon 3f6=backepsilon,bepsi 401=IOcy 402=DJcy 403=GJcy 404=Jukcy 405=DScy 406=Iukcy
407=YIcy 408=Jsercy 409=LJcy 40a=NJcy 40b=TSHcy 40c=KJcy 40e=Ubrcy 40f=DZcy 410=Acy 411=Bcy 412=Vcy 413=Gcy 414=Dcy
415=IEcy 416=ZHcy 417=Zcy 418=Icy 419=Jcy 41a=Kcy 41b=Lcy 41c=Mcy 41d=Ncy 41e=Ocy 41f=Pcy 420=Rcy 421=Scy 422=Tcy
423=Ucy 424=Fcy 425=KHcy 426=TScy 427=CHcy 428=SHcy 429=SHCHcy 42a=HARDcy 42b=Ycy 42c=SOFTcy 42d=Ecy 42e=YUcy
42f=YAcy 430=acy 431=bcy 432=vcy 433=gcy 434=dcy 435=iecy 436=zhcy 437=zcy 438=icy 439=jcy 43a=kcy 43b=lcy 43c=mcy
43d=ncy 43e=ocy 43f=pcy 440=rcy 441=scy 442=tcy 443=ucy 444=fcy 445=khcy 446=tscy 447=chcy 448=shcy 449=shchcy
44a=hardcy 44b=ycy 44c=softcy 44d=ecy 44e=yucy 44f=yacy 451=iocy 452=djcy 453=gjcy 454=jukcy 455=dscy 456=iukcy
457=yicy 458=jsercy 459=ljcy 45a=njcy 45b=tshcy 45c=kjcy 45e=ubrcy 45f=dzcy 2002=ensp 2003=emsp 2004=emsp13
2005=emsp14 2007=numsp 2008=puncsp 2009=ThinSpace,thinsp 200a=VeryThinSpace,hairsp
200b=NegativeMediumSpace,NegativeThickSpace,NegativeThinSpace,NegativeVeryThinSpace,ZeroWidthSpace 200c=zwnj 200d=zwj
200e=lrm 200f=rlm 2010=dash,hyphen 2013=ndash 2014=mdash 2015=horbar 2016=Verbar,Vert 2018=OpenCurlyQuote,lsquo
2019=CloseCurlyQuote,rsquo,rsquor 201a=lsquor,sbquo 201c=OpenCurlyDoubleQuote,ldquo
201d=CloseCurlyDoubleQuote,rdquo,rdquor 201e=bdquo,ldquor 2020=dagger 2021=Dagger,ddagger 2022=bull,bullet 2025=nldr
2026=hellip,mldr 2030=permil 2031=pertenk 2032=prime 2033=Prime 2034=tprime 2035=backprime,bprime 2039=lsaquo
203a=rsaquo 203e=OverBar,oline 2041=caret 2043=hybull 2044=frasl 204f=bsemi 2057=qprime 205f=MediumSpace
205f+200a=ThickSpace 2060=NoBreak 2061=ApplyFunction,af 2062=InvisibleTimes,it 2063=InvisibleComma,ic 20ac=euro
20db=TripleDot,tdot 20dc=DotDot 2102=Copf,complexes 2105=incare 210a=gscr 210b=HilbertSpace,Hscr,hamilt
210c=Hfr,Poincareplane 210d=Hopf,quaternions 210e=planckh 210f=hbar,hslash,planck,plankv 2110=Iscr,imagline
2111=Ifr,Im,image,imagpart 2112=Laplacetrf,Lscr,lagran 2113=ell 2115=Nopf,naturals 2116=numero 2117=copysr
2118=weierp,wp 2119=Popf,primes 211a=Qopf,rationals 211b=Rscr,realine 211c=Re,Rfr,real,realpart 211d=Ropf,reals
211e=rx 2122=TRADE,trade 2124=Zopf,integers 2127=mho 2128=Zfr,zeetrf 2129=iiota 212c=Bernoullis,Bscr,bernou
212d=Cayleys,Cfr 212f=escr 2130=Escr,expectation 2131=Fouriertrf,Fscr 2133=Mellintrf,Mscr,phmmat
2134=order,orderof,oscr 2135=alefsym,aleph 2136=beth 2137=gimel 2138=daleth 2145=CapitalDifferentialD,DD
2146=DifferentialD,dd 2147=ExponentialE,ee,exponentiale 2148=ImaginaryI,ii 2153=frac13 2154=frac23 2155=frac15
2156=frac25 2157=frac35 2158=frac45 2159=frac16 215a=frac56 215b=frac18 215c=frac38 215d=frac58 215e=frac78
2190=LeftArrow,ShortLeftArrow,larr,leftarrow,slarr 2191=ShortUpArrow,UpArrow,uarr,uparrow
2192=RightArrow,ShortRightArrow,rarr,rightarrow,srarr 2193=DownArrow,ShortDownArrow,darr,downarrow
2194=LeftRightArrow,harr,leftrightarrow 2195=UpDownArrow,updownarrow,varr 2196=UpperLeftArrow,nwarr,nwarrow
2197=UpperRightArrow,nearr,nearrow 2198=LowerRightArrow,searr,searrow 2199=LowerLeftArrow,swarr,swarrow
219a=nlarr,nleftarrow 219b=nrarr,nrightarrow 219d=rarrw,rightsquigarrow 219d+338=nrarrw 219e=Larr,twoheadleftarrow
219f=Uarr 21a0=Rarr,twoheadrightarrow 21a1=Darr 21a2=larrtl,leftarrowtail 21a3=rarrtl,rightarrowtail
21a4=LeftTeeArrow,mapstoleft 21a5=UpTeeArrow,mapstoup 21a6=RightTeeArrow,map,mapsto 21a7=DownTeeArrow,mapstodown
21a9=hookleftarrow,larrhk 21aa=hookrightarrow,rarrhk 21ab=larrlp,looparrowleft 21ac=looparrowright,rarrlp
21ad=harrw,leftrightsquigarrow 21ae=nharr,nleftrightarrow 21b0=Lsh,lsh 21b1=Rsh,rsh 21b2=ldsh 21b3=rdsh 21b5=crarr
21b6=cularr,curvearrowleft 21b7=curarr,curvearrowright 21ba=circlearrowleft,olarr 21bb=circlearrowright,orarr
21bc=LeftVector,leftharpoonup,lharu 21bd=DownLeftVector,leftharpoondown,lhard 21be=RightUpVector,uharr,upharpoonright
21bf=LeftUpVector,uharl,upharpoonleft 21c0=RightVector,rharu,rightharpoonup
21c1=DownRightVector,rhard,rightharpoondown 21c2=RightDownVector,dharr,downharpoonright
21c3=LeftDownVector,dharl,downharpoonleft 21c4=RightArrowLeftArrow,rightleftarrows,rlarr 21c5=UpArrowDownArrow,udarr
21c6=LeftArrowRightArrow,leftrightarrows,lrarr 21c7=leftleftarrows,llarr 21c8=upuparrows,uuarr
21c9=rightrightarrows,rrarr 21ca=ddarr,downdownarrows 21cb=ReverseEquilibrium,leftrightharpoons,lrhar
21cc=Equilibrium,rightleftharpoons,rlhar 21cd=nLeftarrow,nlArr 21ce=nLeftrightarrow,nhArr 21cf=nRightarrow,nrArr
21d0=DoubleLeftArrow,Leftarrow,lArr 21d1=DoubleUpArrow,Uparrow,uArr 21d2=DoubleRightArrow,Implies,Rightarrow,rArr
21d3=DoubleDownArrow,Downarrow,dArr 21d4=DoubleLeftRightArrow,Leftrightarrow,hArr,iff
21d5=DoubleUpDownArrow,Updownarrow,vArr 21d6=nwArr 21d7=neArr 21d8=seArr 21d9=swArr 21da=Lleftarrow,lAarr
21db=Rrightarrow,rAarr 21dd=zigrarr 21e4=LeftArrowBar,larrb 21e5=RightArrowBar,rarrb 21f5=DownArrowUpArrow,duarr
21fd=loarr 21fe=roarr 21ff=hoarr 2200=ForAll,forall 2201=comp,complement 2202=PartialD,part 2202+338=npart
2203=Exists,exist 2204=NotExists,nexist,nexists 2205=empty,emptyset,emptyv,varnothing 2207=Del,nabla
2208=Element,in,isin,isinv 2209=NotElement,notin,notinva 220b=ReverseElement,SuchThat,ni,niv
220c=NotReverseElement,notni,notniva 220f=Product,prod 2210=Coproduct,coprod 2211=Sum,sum 2212=minus
2213=MinusPlus,mnplus,mp 2214=dotplus,plusdo 2216=Backslash,setminus,setmn,smallsetminus,ssetmn 2217=lowast
2218=SmallCircle,compfn 221a=Sqrt,radic 221d=Proportional,prop,propto,varpropto,vprop 221e=infin 221f=angrt
2220=ang,angle 2220+20d2=nang 2221=angmsd,measuredangle 2222=angsph 2223=VerticalBar,mid,shortmid,smid
2224=NotVerticalBar,nmid,nshortmid,nsmid 2225=DoubleVerticalBar,par,parallel,shortparallel,spar
2226=NotDoubleVerticalBar,npar,nparallel,nshortparallel,nspar 2227=and,wedge 2228=or,vee 2229=cap 2229+fe00=caps
222a=cup 222a+fe00=cups 222b=Integral,int 222c=Int 222d=iiint,tint 222e=ContourIntegral,conint,oint
222f=Conint,DoubleContourIntegral 2230=Cconint 2231=cwint 2232=ClockwiseContourIntegral,cwconint
2233=CounterClockwiseContourIntegral,awconint 2234=Therefore,there4,therefore 2235=Because,becaus,because 2236=ratio
2237=Colon,Proportion 2238=dotminus,minusd 223a=mDDot 223b=homtht 223c=Tilde,sim,thicksim,thksim 223c+20d2=nvsim
223d=backsim,bsim 223d+331=race 223e=ac,mstpos 223e+333=acE 223f=acd 2240=VerticalTilde,wr,wreath 2241=NotTilde,nsim
2242=EqualTilde,eqsim,esim 2242+338=NotEqualTilde,nesim 2243=TildeEqual,sime,simeq 2244=NotTildeEqual,nsime,nsimeq
2245=TildeFullEqual,cong 2246=simne 2247=NotTildeFullEqual,ncong 2248=TildeTilde,ap,approx,asymp,thickapprox,thkap
2249=NotTildeTilde,nap,napprox 224a=ape,approxeq 224b=apid 224b+338=napid 224c=backcong,bcong 224d=CupCap,asympeq
224d+20d2=nvap 224e=Bumpeq,HumpDownHump,bump 224e+338=NotHumpDownHump,nbump 224f=HumpEqual,bumpe,bumpeq
224f+338=NotHumpEqual,nbumpe 2250=DotEqual,doteq,esdot 2250+338=nedot 2251=doteqdot,eDot 2252=efDot,fallingdotseq
2253=erDot,risingdotseq 2254=Assign,colone,coloneq 2255=ecolon,eqcolon 2256=ecir,eqcirc 2257=circeq,cire 2259=wedgeq
225a=veeeq 225c=triangleq,trie 225f=equest,questeq 2260=NotEqual,ne 2261=Congruent,equiv 2261+20e5=bnequiv
2262=NotCongruent,nequiv 2264=le,leq 2264+20d2=nvle 2265=GreaterEqual,ge,geq 2265+20d2=nvge
2266=LessFullEqual,lE,leqq 2266+338=nlE,nleqq 2267=GreaterFullEqual,gE,geqq 2267+338=NotGreaterFullEqual,ngE,ngeqq
2268=lnE,lneqq 2268+fe00=lvertneqq,lvnE 2269=gnE,gneqq 2269+fe00=gvertneqq,gvnE 226a=Lt,NestedLessLess,ll
226a+20d2=nLt 226a+338=NotLessLess,nLtv 226b=Gt,NestedGreaterGreater,gg 226b+20d2=nGt 226b+338=NotGreaterGreater,nGtv
226c=between,twixt 226d=NotCupCap 226e=NotLess,nless,nlt 226f=NotGreater,ngt,ngtr 2270=NotLessEqual,nle,nleq
2271=NotGreaterEqual,nge,ngeq 2272=LessTilde,lesssim,lsim 2273=GreaterTilde,gsim,gtrsim 2274=NotLessTilde,nlsim
2275=NotGreaterTilde,ngsim 2276=LessGreater,lessgtr,lg 2277=GreaterLess,gl,gtrless 2278=NotLessGreater,ntlg
2279=NotGreaterLess,ntgl 227a=Precedes,pr,prec 227b=Succeeds,sc,succ 227c=PrecedesSlantEqual,prcue,preccurlyeq
227d=SucceedsSlantEqual,sccue,succcurlyeq 227e=PrecedesTilde,precsim,prsim 227f=SucceedsTilde,scsim,succsim
227f+338=NotSucceedsTilde 2280=NotPrecedes,npr,nprec 2281=NotSucceeds,nsc,nsucc 2282=sub,subset
2282+20d2=NotSubset,nsubset,vnsub 2283=Superset,sup,supset 2283+20d2=NotSuperset,nsupset,vnsup 2284=nsub 2285=nsup
2286=SubsetEqual,sube,subseteq 2287=SupersetEqual,supe,supseteq 2288=NotSubsetEqual,nsube,nsubseteq
2289=NotSupersetEqual,nsupe,nsupseteq 228a=subne,subsetneq 228a+fe00=varsubsetneq,vsubne 228b=supne,supsetneq
228b+fe00=varsupsetneq,vsupne 228d=cupdot 228e=UnionPlus,uplus 228f=SquareSubset,sqsub,sqsubset
228f+338=NotSquareSubset 2290=SquareSuperset,sqsup,sqsupset 2290+338=NotSquareSuperset
2291=SquareSubsetEqual,sqsube,sqsubseteq 2292=SquareSupersetEqual,sqsupe,sqsupseteq 2293=SquareIntersection,sqcap
2293+fe00=sqcaps 2294=SquareUnion,sqcup 2294+fe00=sqcups 2295=CirclePlus,oplus 2296=CircleMinus,ominus
2297=CircleTimes,otimes 2298=osol 2299=CircleDot,odot 229a=circledcirc,ocir 229b=circledast,oast
229d=circleddash,odash 229e=boxplus,plusb 229f=boxminus,minusb 22a0=boxtimes,timesb 22a1=dotsquare,sdotb
22a2=RightTee,vdash 22a3=LeftTee,dashv 22a4=DownTee,top 22a5=UpTee,bot,bottom,perp 22a7=models
22a8=DoubleRightTee,vDash 22a9=Vdash 22aa=Vvdash 22ab=VDash 22ac=nvdash 22ad=nvDash 22ae=nVdash 22af=nVDash
22b0=prurel 22b2=LeftTriangle,vartriangleleft,vltri 22b3=RightTriangle,vartriangleright,vrtri
22b4=LeftTriangleEqual,ltrie,trianglelefteq 22b4+20d2=nvltrie 22b5=RightTriangleEqual,rtrie,trianglerighteq
22b5+20d2=nvrtrie 22b6=origof 22b7=imof 22b8=multimap,mumap 22b9=hercon 22ba=intcal,intercal 22bb=veebar 22bd=barvee
22be=angrtvb 22bf=lrtri 22c0=Wedge,bigwedge,xwedge 22c1=Vee,bigvee,xvee 22c2=Intersection,bigcap,xcap
22c3=Union,bigcup,xcup 22c4=Diamond,diam,diamond 22c5=sdot 22c6=Star,sstarf 22c7=divideontimes,divonx 22c8=bowtie
22c9=ltimes 22ca=rtimes 22cb=leftthreetimes,lthree 22cc=rightthreetimes,rthree 22cd=backsimeq,bsime
22ce=curlyvee,cuvee 22cf=curlywedge,cuwed 22d0=Sub,Subset 22d1=Sup,Supset 22d2=Cap 22d3=Cup 22d4=fork,pitchfork
22d5=epar 22d6=lessdot,ltdot 22d7=gtdot,gtrdot 22d8=Ll 22d8+338=nLl 22d9=Gg,ggg 22d9+338=nGg
22da=LessEqualGreater,leg,lesseqgtr 22da+fe00=lesg 22db=GreaterEqualLess,gel,gtreqless 22db+fe00=gesl
22de=cuepr,curlyeqprec 22df=cuesc,curlyeqsucc 22e0=NotPrecedesSlantEqual,nprcue 22e1=NotSucceedsSlantEqual,nsccue
22e2=NotSquareSubsetEqual,nsqsube 22e3=NotSquareSupersetEqual,nsqsupe 22e6=lnsim 22e7=gnsim 22e8=precnsim,prnsim
22e9=scnsim,succnsim 22ea=NotLeftTriangle,nltri,ntriangleleft 22eb=NotRightTriangle,nrtri,ntriangleright
22ec=NotLeftTriangleEqual,nltrie,ntrianglelefteq 22ed=NotRightTriangleEqual,nrtrie,ntrianglerighteq 22ee=vellip
22ef=ctdot 22f0=utdot 22f1=dtdot 22f2=disin 22f3=isinsv 22f4=isins 22f5=isindot 22f5+338=notindot 22f6=notinvc
22f7=notinvb 22f9=isinE 22f9+338=notinE 22fa=nisd 22fb=xnis 22fc=nis 22fd=notnivc 22fe=notnivb 2305=barwed,barwedge
2306=Barwed,doublebarwedge 2308=LeftCeiling,lceil 2309=RightCeiling,rceil 230a=LeftFloor,lfloor
230b=RightFloor,rfloor 230c=drcrop 230d=dlcrop 230e=urcrop 230f=ulcrop 2310=bnot 2312=profline 2313=profsurf
2315=telrec 2316=target 231c=ulcorn,ulcorner 231d=urcorn,urcorner 231e=dlcorn,llcorner 231f=drcorn,lrcorner
2322=frown,sfrown 2323=smile,ssmile 232d=cylcty 232e=profalar 2336=topbot 233d=ovbar 233f=solbar 237c=angzarr
23b0=lmoust,lmoustache 23b1=rmoust,rmoustache 23b4=OverBracket,tbrk 23b5=UnderBracket,bbrk 23b6=bbrktbrk
23dc=OverParenthesis 23dd=UnderParenthesis 23de=OverBrace 23df=UnderBrace 23e2=trpezium 23e7=elinters 2423=blank
24c8=circledS,oS 2500=HorizontalLine,boxh 2502=boxv 250c=boxdr 2510=boxdl 2514=boxur 2518=boxul 251c=boxvr 2524=boxvl
252c=boxhd 2534=boxhu 253c=boxvh 2550=boxH 2551=boxV 2552=boxdR 2553=boxDr 2554=boxDR 2555=boxdL 2556=boxDl
2557=boxDL 2558=boxuR 2559=boxUr 255a=boxUR 255b=boxuL 255c=boxUl 255d=boxUL 255e=boxvR 255f=boxVr 2560=boxVR
2561=boxvL 2562=boxVl 2563=boxVL 2564=boxHd 2565=boxhD 2566=boxHD 2567=boxHu 2568=boxhU 2569=boxHU 256a=boxvH
256b=boxVh 256c=boxVH 2580=uhblk 2584=lhblk 2588=block 2591=blk14 2592=blk12 2593=blk34 25a1=Square,squ,square
25aa=FilledVerySmallSquare,blacksquare,squarf,squf 25ab=EmptyVerySmallSquare 25ad=rect 25ae=marker 25b1=fltns
25b3=bigtriangleup,xutri 25b4=blacktriangle,utrif 25b5=triangle,utri 25b8=blacktriangleright,rtrif
25b9=rtri,triangleright 25bd=bigtriangledown,xdtri 25be=blacktriangledown,dtrif 25bf=dtri,triangledown
25c2=blacktriangleleft,ltrif 25c3=ltri,triangleleft 25ca=loz,lozenge 25cb=cir 25ec=tridot 25ef=bigcirc,xcirc
25f8=ultri 25f9=urtri 25fa=lltri 25fb=EmptySmallSquare 25fc=FilledSmallSquare 2605=bigstar,starf 2606=star 260e=phone
2640=female 2642=male 2660=spades,spadesuit 2663=clubs,clubsuit 2665=hearts,heartsuit 2666=diamondsuit,diams
266a=sung 266d=flat 266e=natur,natural 266f=sharp 2713=check,checkmark 2717=cross 2720=malt,maltese 2736=sext
2758=VerticalSeparator 2772=lbbrk 2773=rbbrk 27c8=bsolhsub 27c9=suphsol 27e6=LeftDoubleBracket,lobrk
27e7=RightDoubleBracket,robrk 27e8=LeftAngleBracket,lang,langle 27e9=RightAngleBracket,rang,rangle 27ea=Lang
27eb=Rang 27ec=loang 27ed=roang 27f5=LongLeftArrow,longleftarrow,xlarr 27f6=LongRightArrow,longrightarrow,xrarr
27f7=LongLeftRightArrow,longleftrightarrow,xharr 27f8=DoubleLongLeftArrow,Longleftarrow,xlArr
27f9=DoubleLongRightArrow,Longrightarrow,xrArr 27fa=DoubleLongLeftRightArrow,Longleftrightarrow,xhArr
27fc=longmapsto,xmap 27ff=dzigrarr 2902=nvlArr 2903=nvrArr 2904=nvHarr 2905=Map 290c=lbarr 290d=bkarow,rbarr
290e=lBarr 290f=dbkarow,rBarr 2910=RBarr,drbkarow 2911=DDotrahd 2912=UpArrowBar 2913=DownArrowBar 2916=Rarrtl
2919=latail 291a=ratail 291b=lAtail 291c=rAtail 291d=larrfs 291e=rarrfs 291f=larrbfs 2920=rarrbfs 2923=nwarhk
2924=nearhk 2925=hksearow,searhk 2926=hkswarow,swarhk 2927=nwnear 2928=nesear,toea 2929=seswar,tosa 292a=swnwar
2933=rarrc 2933+338=nrarrc 2935=cudarrr 2936=ldca 2937=rdca 2938=cudarrl 2939=larrpl 293c=curarrm 293d=cularrp
2945=rarrpl 2948=harrcir 2949=Uarrocir 294a=lurdshar 294b=ldrushar 294e=LeftRightVector 294f=RightUpDownVector
2950=DownLeftRightVector 2951=LeftUpDownVector 2952=LeftVectorBar 2953=RightVectorBar 2954=RightUpVectorBar
2955=RightDownVectorBar 2956=DownLeftVectorBar 2957=DownRightVectorBar 2958=LeftUpVectorBar 2959=LeftDownVectorBar
295a=LeftTeeVector 295b=RightTeeVector 295c=RightUpTeeVector 295d=RightDownTeeVector 295e=DownLeftTeeVector
295f=DownRightTeeVector 2960=LeftUpTeeVector 2961=LeftDownTeeVector 2962=lHar 2963=uHar 2964=rHar 2965=dHar
2966=luruhar 2967=ldrdhar 2968=ruluhar 2969=rdldhar 296a=lharul 296b=llhard 296c=rharul 296d=lrhard
296e=UpEquilibrium,udhar 296f=ReverseUpEquilibrium,duhar 2970=RoundImplies 2971=erarr 2972=simrarr 2973=larrsim
2974=rarrsim 2975=rarrap 2976=ltlarr 2978=gtrarr 2979=subrarr 297b=suplarr 297c=lfisht 297d=rfisht 297e=ufisht
297f=dfisht 2985=lopar 2986=ropar 298b=lbrke 298c=rbrke 298d=lbrkslu 298e=rbrksld 298f=lbrksld 2990=rbrkslu
2991=langd 2992=rangd 2993=lparlt 2994=rpargt 2995=gtlPar 2996=ltrPar 299a=vzigzag 299c=vangrt 299d=angrtvbd
29a4=ange 29a5=range 29a6=dwangle 29a7=uwangle 29a8=angmsdaa 29a9=angmsdab 29aa=angmsdac 29ab=angmsdad 29ac=angmsdae
29ad=angmsdaf 29ae=angmsdag 29af=angmsdah 29b0=bemptyv 29b1=demptyv 29b2=cemptyv 29b3=raemptyv 29b4=laemptyv
29b5=ohbar 29b6=omid 29b7=opar 29b9=operp 29bb=olcross 29bc=odsold 29be=olcir 29bf=ofcir 29c0=olt 29c1=ogt
29c2=cirscir 29c3=cirE 29c4=solb 29c5=bsolb 29c9=boxbox 29cd=trisb 29ce=rtriltri 29cf=LeftTriangleBar
29cf+338=NotLeftTriangleBar 29d0=RightTriangleBar 29d0+338=NotRightTriangleBar 29dc=iinfin 29dd=infintie 29de=nvinfin
29e3=eparsl 29e4=smeparsl 29e5=eqvparsl 29eb=blacklozenge,lozf 29f4=RuleDelayed 29f6=dsol 2a00=bigodot,xodot
2a01=bigoplus,xoplus 2a02=bigotimes,xotime 2a04=biguplus,xuplus 2a06=bigsqcup,xsqcup 2a0c=iiiint,qint 2a0d=fpartint
2a10=cirfnint 2a11=awint 2a12=rppolint 2a13=scpolint 2a14=npolint 2a15=pointint 2a16=quatint 2a17=intlarhk
2a22=pluscir 2a23=plusacir 2a24=simplus 2a25=plusdu 2a26=plussim 2a27=plustwo 2a29=mcomma 2a2a=minusdu 2a2d=loplus
2a2e=roplus 2a2f=Cross 2a30=timesd 2a31=timesbar 2a33=smashp 2a34=lotimes 2a35=rotimes 2a36=otimesas 2a37=Otimes
2a38=odiv 2a39=triplus 2a3a=triminus 2a3b=tritime 2a3c=intprod,iprod 2a3f=amalg 2a40=capdot 2a42=ncup 2a43=ncap
2a44=capand 2a45=cupor 2a46=cupcap 2a47=capcup 2a48=cupbrcap 2a49=capbrcup 2a4a=cupcup 2a4b=capcap 2a4c=ccups
2a4d=ccaps 2a50=ccupssm 2a53=And 2a54=Or 2a55=andand 2a56=oror 2a57=orslope 2a58=andslope 2a5a=andv 2a5b=orv
2a5c=andd 2a5d=ord 2a5f=wedbar 2a66=sdote 2a6a=simdot 2a6d=congdot 2a6d+338=ncongdot 2a6e=easter 2a6f=apacir 2a70=apE
2a70+338=napE 2a71=eplus 2a72=pluse 2a73=Esim 2a74=Colone 2a75=Equal 2a77=ddotseq,eDDot 2a78=equivDD 2a79=ltcir
2a7a=gtcir 2a7b=ltquest 2a7c=gtquest 2a7d=LessSlantEqual,leqslant,les 2a7d+338=NotLessSlantEqual,nleqslant,nles
2a7e=GreaterSlantEqual,geqslant,ges 2a7e+338=NotGreaterSlantEqual,ngeqslant,nges 2a7f=lesdot 2a80=gesdot 2a81=lesdoto
2a82=gesdoto 2a83=lesdotor 2a84=gesdotol 2a85=lap,lessapprox 2a86=gap,gtrapprox 2a87=lne,lneq 2a88=gne,gneq
2a89=lnap,lnapprox 2a8a=gnap,gnapprox 2a8b=lEg,lesseqqgtr 2a8c=gEl,gtreqqless 2a8d=lsime 2a8e=gsime 2a8f=lsimg
2a90=gsiml 2a91=lgE 2a92=glE 2a93=lesges 2a94=gesles 2a95=els,eqslantless 2a96=egs,eqslantgtr 2a97=elsdot 2a98=egsdot
2a99=el 2a9a=eg 2a9d=siml 2a9e=simg 2a9f=simlE 2aa0=simgE 2aa1=LessLess 2aa1+338=NotNestedLessLess
2aa2=GreaterGreater 2aa2+338=NotNestedGreaterGreater 2aa4=glj 2aa5=gla 2aa6=ltcc 2aa7=gtcc 2aa8=lescc 2aa9=gescc
2aaa=smt 2aab=lat 2aac=smte 2aac+fe00=smtes 2aad=late 2aad+fe00=lates 2aae=bumpE 2aaf=PrecedesEqual,pre,preceq
2aaf+338=NotPrecedesEqual,npre,npreceq 2ab0=SucceedsEqual,sce,succeq 2ab0+338=NotSucceedsEqual,nsce,nsucceq 2ab3=prE
2ab4=scE 2ab5=precneqq,prnE 2ab6=scnE,succneqq 2ab7=prap,precapprox 2ab8=scap,succapprox 2ab9=precnapprox,prnap
2aba=scnap,succnapprox 2abb=Pr 2abc=Sc 2abd=subdot 2abe=supdot 2abf=subplus 2ac0=supplus 2ac1=submult 2ac2=supmult
2ac3=subedot 2ac4=supedot 2ac5=subE,subseteqq 2ac5+338=nsubE,nsubseteqq 2ac6=supE,supseteqq 2ac6+338=nsupE,nsupseteqq
2ac7=subsim 2ac8=supsim 2acb=subnE,subsetneqq 2acb+fe00=varsubsetneqq,vsubnE 2acc=supnE,supsetneqq
2acc+fe00=varsupsetneqq,vsupnE 2acf=csub 2ad0=csup 2ad1=csube 2ad2=csupe 2ad3=subsup 2ad4=supsub 2ad5=subsub
2ad6=supsup 2ad7=suphsub 2ad8=supdsub 2ad9=forkv 2ada=topfork 2adb=mlcp 2ae4=Dashv,DoubleLeftTee 2ae6=Vdashl
2ae7=Barv 2ae8=vBar 2ae9=vBarv 2aeb=Vbar 2aec=Not 2aed=bNot 2aee=rnmid 2aef=cirmid 2af0=midcir 2af1=topcir 2af2=nhpar
2af3=parsim 2afd=parsl 2afd+20e5=nparsl fb00=fflig fb01=filig fb02=fllig fb03=ffilig fb04=ffllig 1d49c=Ascr
1d49e=Cscr 1d49f=Dscr 1d4a2=Gscr 1d4a5=Jscr 1d4a6=Kscr 1d4a9=Nscr 1d4aa=Oscr 1d4ab=Pscr 1d4ac=Qscr 1d4ae=Sscr
1d4af=Tscr 1d4b0=Uscr 1d4b1=Vscr 1d4b2=Wscr 1d4b3=Xscr 1d4b4=Yscr 1d4b5=Zscr 1d4b6=ascr 1d4b7=bscr 1d4b8=cscr
1d4b9=dscr 1d4bb=fscr 1d4bd=hscr 1d4be=iscr 1d4bf=jscr 1d4c0=kscr 1d4c1=lscr 1d4c2=mscr 1d4c3=nscr 1d4c5=pscr
1d4c6=qscr 1d4c7=rscr 1d4c8=sscr 1d4c9=tscr 1d4ca=uscr 1d4cb=vscr 1d4cc=wscr 1d4cd=xscr 1d4ce=yscr 1d4cf=zscr
1d504=Afr 1d505=Bfr 1d507=Dfr 1d508=Efr 1d509=Ffr 1d50a=Gfr 1d50d=Jfr 1d50e=Kfr 1d50f=Lfr 1d510=Mfr 1d511=Nfr
1d512=Ofr 1d513=Pfr 1d514=Qfr 1d516=Sfr 1d517=Tfr 1d518=Ufr 1d519=Vfr 1d51a=Wfr 1d51b=Xfr 1d51c=Yfr 1d51e=afr
1d51f=bfr 1d520=cfr 1d521=dfr 1d522=efr 1d523=ffr 1d524=gfr 1d525=hfr 1d526=ifr 1d527=jfr 1d528=kfr 1d529=lfr
1d52a=mfr 1d52b=nfr 1d52c=ofr 1d52d=pfr 1d52e=qfr 1d52f=rfr 1d530=sfr 1d531=tfr 1d532=ufr 1d533=vfr 1d534=wfr
1d535=xfr 1d536=yfr 1d537=zfr 1d538=Aopf 1d539=Bopf 1d53b=Dopf 1d53c=Eopf 1d53d=Fopf 1d53e=Gopf 1d540=Iopf 1d541=Jopf
1d542=Kopf 1d543=Lopf 1d544=Mopf 1d546=Oopf 1d54a=Sopf 1d54b=Topf 1d54c=Uopf 1d54d=Vopf 1d54e=Wopf 1d54f=Xopf
1d550=Yopf 1d552=aopf 1d553=bopf 1d554=copf 1d555=dopf 1d556=eopf 1d557=fopf 1d558=gopf 1d559=hopf 1d55a=iopf
1d55b=jopf 1d55c=kopf 1d55d=lopf 1d55e=mopf 1d55f=nopf 1d560=oopf 1d561=popf 1d562=qopf 1d563=ropf 1d564=sopf
1d565=topf 1d566=uopf 1d567=vopf 1d568=wopf 1d569=xopf 1d56a=yopf 1d56b=zopf
'@
        $names = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
        foreach ($entry in ($data -split '\s+')) {
            $scalars, $aliases = $entry.Split([char]'=')
            $value = -join @(foreach ($s in $scalars.Split([char]'+')) { [char]::ConvertFromUtf32([Convert]::ToInt32($s, 16)) })
            foreach ($name in $aliases.Split([char]',')) { $names.Add($name, $value) }
        }
        return ,$names
    }

    $docNamedReferences = $null
    function ConvertFrom-DocDestination([string]$Raw) {
        # Match escapes and references together, without decoding the result a second time.
        [regex]::Replace($Raw, '\\([!-/:-@\[-`{-~])|&(?:#([0-9]{1,7})|#[xX]([0-9a-fA-F]{1,6})|([a-zA-Z][a-zA-Z0-9]*));', {
            param($m)
            if ($m.Groups[1].Success) { return $m.Groups[1].Value }
            if ($m.Groups[4].Success) {
                if ($null -eq $script:docNamedReferences) { $script:docNamedReferences = Get-HtmlNamedReferences }
                $value = ''
                if ($script:docNamedReferences.TryGetValue($m.Groups[4].Value, [ref]$value)) { return $value }
                return $m.Value
            }
            $code = if ($m.Groups[2].Success) { [int]$m.Groups[2].Value } else { [Convert]::ToInt32($m.Groups[3].Value, 16) }
            if ($code -eq 0 -or $code -gt 0x10ffff -or ($code -ge 0xd800 -and $code -le 0xdfff)) { $code = 0xfffd }
            return [char]::ConvertFromUtf32($code)
        })
    }

    function Get-PublicDocRules([string]$Name, [string]$Text) {
        $rules = [Collections.Generic.HashSet[string]]::new()
        $text = $Text -replace '\r\n?', "`n"
        $header = [regex]::Match($text, '(?m)\A---[ \t]*\n([\s\S]*?)^---[ \t]*$')
        $body = $header.Groups[1].Value
        $firstKey = [regex]::Match($body, '(?m)^( *)(?![ \t#\n])[^\n]+?:(?=[ \t]|$)')
        $indent = $firstKey.Groups[1].Value
        $fields = if ($firstKey.Success) {
            ($body.Split([char]10) | Where-Object { $_.StartsWith($indent) } | ForEach-Object { $_.Substring($indent.Length) }) -join "`n"
        }
        if ($fields -match '(?m)^["'']?document_type["'']?[ \t]*:[ \t]+["'']?(?:work_order|dispatch|worker_report|coordinator_summary)["'']?[ \t]*(?:#.*)?$' -and
            $fields -match '(?m)^["'']?(?:work_order_id|attempt_id|writeScope)["'']?[ \t]*:([ \t]|$)') {
            [void]$rules.Add('private exchange frontmatter: remove internal dispatch metadata')
        }
        foreach ($block in (Get-MarkdownProse $text)) {
            if ($block -match '(?:^|\s)file://[^\s<>]') { [void]$rules.Add('file URI: use a repository link or public URL') }
            $opens = [Collections.Generic.Stack[int]]::new()
            foreach ($token in [regex]::Matches($block, '\\[!-/:-@\[-`{-~]|<(?i:file)://[^<>\x00-\x20]*>|\[|\]')) {
                if ($token.Value[0] -eq '<') { [void]$rules.Add('file URI: use a repository link or public URL'); continue }
                if ($token.Value -eq '[') { $opens.Push($token.Index); continue }
                if ($token.Value -ne ']' -or !$opens.Count) { continue }
                $start = $opens.Pop()
                $end = $token.Index + 1
                if ($end -ge $block.Length) { continue }
                $inline = $block[$end] -eq '('
                if (!$inline) {
                    $lineStart = $block.LastIndexOf([char]10, $start) + 1
                    if ($block[$end] -ne ':' -or $block.Substring($lineStart, $start - $lineStart) -notmatch '^ {0,3}$') { continue }
                }
                $target = Get-LinkDestination $block.Substring($end + 1) $inline
                if (!$target) { continue }
                if ($target.StartsWith('file://', [StringComparison]::OrdinalIgnoreCase)) {
                    [void]$rules.Add('file URI: use a repository link or public URL')
                    continue
                }
                if ($target -match '^(?:[a-z][a-z0-9+.-]*:|/|#|\?)') { continue }
                $local = [regex]::Replace(($target -split '[?#]', 2)[0], '(?:%[0-9a-fA-F]{2})+', {
                    param($run)
                    $octets = [byte[]]::new($run.Length / 3)
                    for ($i = 0; $i -lt $octets.Length; $i++) { $octets[$i] = [Convert]::ToByte($run.Value.Substring(3 * $i + 1, 2), 16) }
                    [Text.Encoding]::UTF8.GetString($octets)
                }).Replace('\', '/')
                if ($local -match '[\x00-\x1f\x7f]') {
                    [void]$rules.Add('invalid link target: remove control characters from the path')
                    continue
                }
                $sourceDir = [IO.Path]::GetDirectoryName([IO.Path]::Combine($root, $Name))
                $resolved = [IO.Path]::GetFullPath($local, $sourceDir)
                $rel = [IO.Path]::GetRelativePath($root, $resolved)
                if ($rel -eq '..' -or $rel.StartsWith('..' + [IO.Path]::DirectorySeparatorChar) -or [IO.Path]::IsPathRooted($rel)) {
                    [void]$rules.Add('repo-escaping relative link: link inside the repository or use a public URL')
                }
            }
        }
        $rules
    }

    # Native text pipelines transcode stdout. Read Git metadata and blobs through
    # the byte stream, using the same Markdown decoder as for working files.
    function Read-DocGitBytes([string[]]$Arguments) {
        $start = [Diagnostics.ProcessStartInfo]::new('git')
        $start.WorkingDirectory = $root
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $start.RedirectStandardOutput = $true
        $start.RedirectStandardError = $true
        foreach ($arg in $Arguments) { $start.ArgumentList.Add($arg) }
        $proc = [Diagnostics.Process]::Start($start)
        $buffer = [IO.MemoryStream]::new()
        try {
            $errors = $proc.StandardError.ReadToEndAsync()
            $proc.StandardOutput.BaseStream.CopyTo($buffer)
            $proc.WaitForExit()
            [void]$errors.GetAwaiter().GetResult()
            if ($proc.ExitCode -ne 0) { throw "Cannot read public-doc input (git $($Arguments[0]), exit $($proc.ExitCode))." }
            return ,$buffer.ToArray()
        } finally {
            $proc.Dispose()
            $buffer.Dispose()
        }
    }

    function Read-DocGit([string[]]$Arguments) {
        [Text.Encoding]::UTF8.GetString((Read-DocGitBytes $Arguments))
    }

    function Get-WorkingDocPath([string]$Name, [switch]$Candidate) {
        $file = $root
        foreach ($part in $Name.Replace([IO.Path]::DirectorySeparatorChar, [char]'/').Split([char]'/')) {
            if (!$part) { continue }
            if ([IO.Path]::IsPathRooted($part)) { throw 'Candidate path must be repository-relative.' }
            if ($part -eq '..' -and $file -eq $root) { throw 'Candidate path escapes the repository.' }
            $file = [IO.Path]::GetFullPath($part, $file)
            try { $attrs = [IO.File]::GetAttributes($file) }
            catch [IO.FileNotFoundException], [IO.DirectoryNotFoundException] {
                if ($Candidate) { throw "Candidate path is missing: $Name" }
                return
            }
            if ($attrs -band [IO.FileAttributes]::ReparsePoint) {
                if ($Candidate) { throw "Candidate path contains a symbolic link or reparse point: $Name" }
                return
            }
        }
        if (($attrs -band [IO.FileAttributes]::Device) -or !(Test-Path -LiteralPath $file -PathType Leaf)) {
            if ($Candidate) { throw "Candidate is not a regular file: $Name" }
            return
        }
        if (!$IsWindows) {
            # On Unix, FileAttributes alone does not distinguish a FIFO from a regular file.
            $PSNativeCommandUseErrorActionPreference = $false
            & test -f $file
            if ($LASTEXITCODE -ne 0) {
                if ($Candidate) { throw "Candidate is not a regular file: $Name" }
                return
            }
        }
        return $file
    }

    function ConvertFrom-MarkdownBytes([byte[]]$Bytes) {
        $offset = 0
        $encoding = [Text.UTF8Encoding]::new($false, $true)
        if ($Bytes.Length -ge 2 -and (($Bytes[0] -eq 255 -and $Bytes[1] -eq 254) -or ($Bytes[0] -eq 254 -and $Bytes[1] -eq 255))) {
            $encoding = [Text.UnicodeEncoding]::new(($Bytes[0] -eq 254), $false, $true)
            $offset = 2
        } elseif ($Bytes.Length -ge 3 -and $Bytes[0] -eq 239 -and $Bytes[1] -eq 187 -and $Bytes[2] -eq 191) {
            $offset = 3
        }
        $text = $encoding.GetString($Bytes, $offset, $Bytes.Length - $offset)
        if ($text -match '[\x00-\x08\x0b\x0c\x0e-\x1f\x7f]') { throw 'Binary Markdown' }
        return $text
    }

    function Test-DocFile([string]$Name, [string]$Blob, [string]$Revision) {
        if ($Name -notmatch '\.md$' -or $Name -match '^dist[\\/]') { return }
        $label = if ($env:GITHUB_ACTIONS -eq 'true') { '(see local audit)' } elseif ($Revision) { $Revision + ':' + $Name } else { $Name }
        try {
            if ($Blob) { $bytes = Read-DocGitBytes @('cat-file', 'blob', $Blob) }
            else {
                $file = Get-WorkingDocPath $Name -Candidate:([bool]$CandidateList)
                if (!$file) { return }
                $bytes = [IO.File]::ReadAllBytes($file)
            }
            if ($null -eq $bytes) { return }
            $content = ConvertFrom-MarkdownBytes $bytes
        } catch {
            Add-Failure "public-doc ${label}: encoding: unreadable or binary Markdown; use UTF-8 or BOM-marked UTF-16" ''
            return
        }
        foreach ($rule in (Get-PublicDocRules $Name $content)) { Add-Failure "public-doc ${label}: $rule" '' }
    }

    if ($Staged -or $CandidateList) {
        if ($Staged) {
            foreach ($record in (Read-DocGit @('ls-files', '--stage', '-z')).Split([char]0)) {
                if ($record -cmatch '^(?:100644|100755) [0-9a-f]+ [0-3]\t([\s\S]+)$') {
                    $name = $Matches[1]
                    Test-DocFile $name (':' + $name) ''
                }
            }
        } else {
            $names = @([IO.File]::ReadAllLines($CandidateList) | ForEach-Object { $_.Trim() } | Where-Object { $_ })
            if (!$names.Count) { throw 'Candidate list is empty.' }
            foreach ($name in $names) {
                if ([IO.Path]::IsPathRooted($name)) { throw 'Candidate path must be repository-relative.' }
                if ($name -match '(^|[\\/])(dist|bin|obj|\.git)([\\/]|$)') { throw 'Candidate list includes a private or ignored path.' }
                $rel = [IO.Path]::GetRelativePath($root, [IO.Path]::GetFullPath($name, $root))
                if ($rel -eq '..' -or $rel.StartsWith('..' + [IO.Path]::DirectorySeparatorChar) -or [IO.Path]::IsPathRooted($rel)) {
                    throw 'Candidate path escapes the repository.'
                }
                [void](Get-WorkingDocPath $name -Candidate)
            }
            foreach ($name in $names) { Test-DocFile $name '' '' }
        }
        if ($failures.Count) { $failures | Write-Output; exit 1 }
        Write-Host 'PUBLIC-DOC AUDIT CLEAN (Markdown only)'
        exit 0
    }

    foreach ($name in (Read-DocGit @('ls-files', '-z')).Split([char]0)) {
        Test-DocFile $name '' ''
    }

    # ---- vector1：工作树（已跟踪文本；二进制归 vector4 的结构化解析） ----
    $vector1Checks = [ordered]@{
        'personal-path'           = $pathPattern
        'unc-path'                = $uncPattern
        'posix-home'              = $posixHomePattern
        'published-file-id-value' = $publishedFileIdValuePattern
    }
    foreach ($name in $credPatterns.Keys) { $vector1Checks["credential '$name'"] = $credPatterns[$name] }

    foreach ($label in $vector1Checks.Keys) {
        # -e 是必须的：私钥标记与 UNC 以 '-'/'\' 开头，会被当成选项（git exit 129）。
        # -I：跳过二进制——压缩图像流里随机出现"守卫+字母+冒号+斜杠"四字节组，-a 必误报
        # （校准实锤：Preview.png 的 IDAT 流命中假路径）。二进制由 vector4 按结构扫。
        $result = Invoke-Git @('grep', '-l', '-I', '-E', '-e', $vector1Checks[$label], '--', '.')
        if ($result.ExitCode -ne 0 -and $result.ExitCode -ne 1) {
            Add-Failure "vector1 scan failed for $label (git exit $($result.ExitCode))" ''
            continue
        }
        $hits = Select-Unique $result.Lines
        if ($hits.Count -gt 0) { Add-Failure "vector1 working-tree $label" ($hits -join $newLine) }
    }
    $trackedIdFile = Select-Unique ((Invoke-Git @('ls-files', '--', 'About/PublishedFileId.txt')).Lines)
    if ($trackedIdFile.Count -gt 0) { Add-Failure 'vector1 PublishedFileId.txt is tracked' ($trackedIdFile -join $newLine) }
    # 文件名本身（校准盲区 4）：内容干净不代表"含个人用户名的文件名"没漏（示例刻意不写真名，见 vector5）。
    $allTracked = (Invoke-Git @('ls-files')).Lines
    $badNames = Select-Unique @($allTracked | Where-Object {
        $_ -match '[A-Za-z]:' -or $_ -match '(?i)(^|/)Users?/' -or $_ -match '(?i)workspace' -or $_ -match '(?i)\\\\'
    })
    if ($badNames.Count -gt 0) { Add-Failure 'vector1 tracked filename leaks a local path' ($badNames -join $newLine) }
    # 内容邮箱（校准盲区 3）：逐命中行过白名单。
    $emailHits = @((Invoke-Git @('grep', '-n', '-I', '-E', '-e', $emailPattern, '--', '.')).Lines |
        Where-Object { $_ -notmatch $emailAllowlist })
    if ($emailHits.Count -gt 0) { Add-Failure 'vector1 email address in tracked text' (($emailHits | ForEach-Object { ($_ -split ':', 3)[0..1] -join ':' }) -join $newLine) }
    Write-Host 'vector1 (working tree): scanned'

    # ---- vector2：提交信息（subject + body + annotated tag 消息，校准盲区 5） ----
    $messageText = ((Invoke-Git @('log', '--all', '--format=%s%n%b')).Lines -join $newLine)
    $tagMessages = ((Invoke-Git @('for-each-ref', 'refs/tags', '--format=%(contents)')).Lines -join $newLine)
    $messageText = $messageText + $newLine + $tagMessages
    $vector2Checks = [ordered]@{
        'personal-path'           = $pathPatternNet
        'published-file-id-value' = $publishedFileIdValuePattern
    }
    foreach ($name in $credPatterns.Keys) { $vector2Checks["credential '$name'"] = $credPatterns[$name] }

    foreach ($label in $vector2Checks.Keys) {
        $matches = @([regex]::Matches($messageText, $vector2Checks[$label]))
        if ($matches.Count -gt 0) {
            $samples = Select-Unique @($matches | ForEach-Object { $_.Value.Substring(0, [Math]::Min(48, $_.Value.Length)) })
            Add-Failure "vector2 commit messages $label (x $($matches.Count))" 'Matched content withheld; inspect the referenced revision locally.'
        }
    }
    Write-Host 'vector2 (commit messages): scanned'

    # ---- 身份面：author 与 committer 分开收集（合并格式串会把两个身份塞进一行，单身份正则看不见） ----
    $authors = Select-Unique ((Invoke-Git @('log', '--all', '--format=%an <%ae>')).Lines)
    $committers = Select-Unique ((Invoke-Git @('log', '--all', '--format=%cn <%ce>')).Lines)
    $identities = Select-Unique ($authors + $committers)
    $noreplyPattern = '^[^<]+ <[0-9]+\+[^@]+@users\.noreply\.github\.com>$'
    $botPattern = '^GitHub <noreply@github\.com>$'
    $badIdentities = @($identities | Where-Object { $_ -notmatch $noreplyPattern -and $_ -notmatch $botPattern })
    if ($identities.Count -eq 0) { Add-Failure 'identity scan found no commits' '' }
    if ($badIdentities.Count -gt 0) {
        Add-Failure "identity: $($badIdentities.Count) non-noreply identity/identities" 'Identity values withheld; inspect git author/committer locally.'
    }
    Write-Host "identity: $($identities.Count) unique identity/identities, all noreply"

    # ---- vector3：历史 blob（-FullHistory） ----
    if ($FullHistory) {
        $revs = @((Invoke-Git @('rev-list', '--all')).Lines | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
        Write-Host "vector3 (historical blobs): scanning $($revs.Count) revisions"
        $vector3Checks = [ordered]@{
            'personal-path'           = $pathPattern
            'unc-path'                = $uncPattern
            'posix-home'              = $posixHomePattern
            'published-file-id-value' = $publishedFileIdValuePattern
        }
        foreach ($name in $credPatterns.Keys) { $vector3Checks["credential '$name'"] = $credPatterns[$name] }

        foreach ($label in $vector3Checks.Keys) {
            $result = Invoke-Git (@('grep', '-l', '-I', '-E', '-e', $vector3Checks[$label]) + $revs)
            if ($result.ExitCode -ne 0 -and $result.ExitCode -ne 1) {
                Add-Failure "vector3 scan failed for $label (git exit $($result.ExitCode))" ''
                continue
            }
            $unknown = New-Object 'System.Collections.Generic.List[string]'
            foreach ($line in $result.Lines) {
                if ([string]::IsNullOrWhiteSpace($line)) { continue }
                $parts = $line -split ':', 2
                if ($parts.Count -ne 2 -or [string]::IsNullOrWhiteSpace($parts[0]) -or [string]::IsNullOrWhiteSpace($parts[1])) {
                    Add-Failure "vector3 hit is missing revision or path for $label" $line
                    continue
                }
                $rev = $parts[0]
                $path = $parts[1]
                $spec = $rev + ':' + $path
                $blobResult = Invoke-Git @('rev-parse', '--verify', $spec)
                if ($blobResult.ExitCode -ne 0 -or $blobResult.Lines.Count -lt 1 -or [string]::IsNullOrWhiteSpace([string]$blobResult.Lines[0])) {
                    Add-Failure "vector3 blob resolution failed for $spec (git exit $($blobResult.ExitCode))" ''
                    continue
                }
                $blobId = ([string]$blobResult.Lines[0]).Trim()
                if (Test-KnownHistoryDebt $label $path $blobId) { Add-KnownHit "$label : $path : $blobId" }
                else { $unknown.Add("$path : $blobId") }
            }
            if ($unknown.Count -gt 0) { Add-Failure "vector3 historical $label" (($unknown | Sort-Object -Unique) -join $newLine) }
        }
        Write-Host "vector3 (historical blobs): scanned; accepted exact history tuples: $(@($knownHits | Sort-Object -Unique).Count)"
        # 历史二进制：-I 跳过（同上，误报问题）；泄漏一旦入史即归 vector3 台账管，
        # 而当前工作树的二进制由 vector4 结构化复核 —— 发布前两者都跑，覆盖面闭合。
    }
    else {
        Write-Host 'vector3 (historical blobs): SKIPPED (pass -FullHistory for the pre-push check)'
    }

    # ---- vector4：二进制元数据（工作树；git grep -I 的盲区，校准盲区 1） ----
    # 不做"整文件字节扫"：压缩图像流里随机出现"字母:斜杠"四字节组，误报率与文件体积成正比
    # （校准实测：Preview.png 的 IDAT 流命中两条假路径）。改为**结构化解析**：
    # PNG 只读元数据块（tEXt/iTXt/zTXt/eXIf，首个 IDAT 前），DLL/其余只读字符串表
    # （ASCII 与 UTF-16LE 连续可打印段）——泄漏真会藏的位置，噪音进不来。
    function Get-PngMetadataText([byte[]]$bytes) {
        $sb = New-Object Text.StringBuilder
        $names = New-Object 'System.Collections.Generic.List[string]'
        $i = 8
        while ($i + 12 -le $bytes.Length) {
            $len = ([int]$bytes[$i] -shl 24) -bor ([int]$bytes[$i+1] -shl 16) -bor ([int]$bytes[$i+2] -shl 8) -bor [int]$bytes[$i+3]
            if ($len -lt 0 -or $i + 12 + $len -gt $bytes.Length) { break }
            $type = [Text.Encoding]::ASCII.GetString($bytes, $i + 4, 4)
            if ($type -eq 'IDAT') { break }
            if ($type -in @('tEXt', 'iTXt', 'zTXt', 'eXIf')) {
                [void]$names.Add($type)
                [void]$sb.AppendLine($type + ': ' + [Text.Encoding]::GetEncoding('latin1').GetString($bytes, $i + 8, [Math]::Min($len, 4096)))
            }
            $i += 12 + $len
        }
        return [pscustomobject]@{ Text = $sb.ToString(); Names = $names }
    }
    function Get-PrintableStrings([byte[]]$bytes, [int]$min = 6) {
        $out = New-Object 'System.Collections.Generic.List[string]'
        foreach ($encoding in @([Text.Encoding]::ASCII, [Text.Encoding]::Unicode)) {
            $text = $encoding.GetString($bytes, 0, $bytes.Length - ($bytes.Length % 2))
            $sb = New-Object Text.StringBuilder
            foreach ($ch in $text.ToCharArray()) {
                if ([int]$ch -ge 32 -and [int]$ch -le 126) { [void]$sb.Append($ch) }
                else { if ($sb.Length -ge $min) { $out.Add($sb.ToString()) }; [void]$sb.Clear() }
            }
            if ($sb.Length -ge $min) { $out.Add($sb.ToString()) }
        }
        return $out
    }
    $binaries = @($allTracked | Where-Object { $_ -match $binaryExtPattern })
    $binaryChunks = New-Object 'System.Collections.Generic.List[string]'
    foreach ($b in $binaries) {
        # A deletion in the working tree is not readable metadata; history is scanned separately.
        if (-not (Test-Path -LiteralPath (Join-Path $root $b))) { continue }
        $bytes = [IO.File]::ReadAllBytes((Join-Path $root ($b -replace '/', [IO.Path]::DirectorySeparatorChar)))
        $regions = New-Object 'System.Collections.Generic.List[string]'
        if ($b -match '\.png$') {
            $meta = Get-PngMetadataText $bytes
            if ($meta.Text) { $regions.Add($meta.Text) }
            if ($meta.Names.Count -gt 0) {
                $binaryChunks.Add("$b : metadata chunks: $((($meta.Names | Sort-Object -Unique) -join ', '))")
            }
        }
        else {
            foreach ($s in Get-PrintableStrings $bytes) { $regions.Add($s) }
        }
        foreach ($region in $regions) {
            foreach ($p in @($pathPatternNet, $emailPattern, $credPatterns.Values)) {
                foreach ($m in [regex]::Matches($region, $p)) {
                    if ($p -eq $emailPattern -and $m.Value -match $emailAllowlist) { continue }
                    Add-Failure "vector4 binary metadata $b" 'Matched metadata withheld; inspect this file locally.'
                }
            }
        }
    }
    if ($binaries.Count -gt 0) {
        Write-Host "vector4 (binary metadata): scanned $($binaries.Count) tracked binary file(s)"
        foreach ($c in ($binaryChunks | Sort-Object -Unique)) { Write-Host "  [chunk] $c" }
        Write-Host '  REMINDER: image pixels, including visible screenshot content, do not require manual privacy review.'
        Write-Host '            Other privacy gates and rendering/interaction quality checks remain unchanged.'
    }
    else {
        Write-Host 'vector4 (binary metadata): no tracked binaries'
    }

    # ---- vector5：扫描器自匿名（2026-10-05 校准）----
    # 维护隐私的表不得自身成为隐私：扫描器源码、台账、注释里不得存任何真实个人值。
    # 本门从运行时环境派生 token（用户名、机器名）—— 源码只引用 $env 变量、绝不写字面量 ——
    # 再反查全部已跟踪文本：个人 token 以独立词出现即判定"有人把隐私写进了仓库"（可能就是本脚本）。
    # 结构性保证：个人值只活在跑门的这台机器上，从不落进门的文本或仓库。
    # 只在真正的托管 runner 上跳过：GitHub/Azure runner 的用户名是通用构建账号（常是 "admin"、
    # "runner" 这类高频词，反查必误报），且那不是维护者的秘密。本地即便 shell 设了泛 CI=true
    # 也要跑 —— 那台机器的 $env:USERNAME 恰恰就是本门要护住的真值。
    if ($env:GITHUB_ACTIONS -eq 'true' -or $env:TF_BUILD -eq 'true') {
        Write-Host 'vector5 (scanner anonymity): SKIPPED on hosted runner (runner identity is not the maintainer secret)'
    }
    else {
        $userToken = if ([string]::IsNullOrWhiteSpace($env:USERNAME)) { [Environment]::UserName } else { $env:USERNAME }
        $machineToken = if ([string]::IsNullOrWhiteSpace($env:COMPUTERNAME)) { [Environment]::MachineName } else { $env:COMPUTERNAME }
        $anonTokens = @(@($userToken, $machineToken) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique)
        if ($anonTokens.Count -eq 0) {
            Add-Failure 'vector5 anonymity was not checked: no runtime identity tokens available' 'Neither environment nor .NET supplied a non-empty runtime identity.'
        }
        $anonLeaks = New-Object 'System.Collections.Generic.List[string]'
        foreach ($tok in $anonTokens) {
            # -F 定值搜（避开 ERE 转义地狱），再在 PowerShell 侧用 .NET 词边界精判，
            # 挡掉 interface/safety 这类长词里的巧合子串，只逮独立个人词。
            $raw = (Invoke-Git @('grep', '-n', '-I', '-F', '-e', $tok, '--', '.')).Lines
            $pattern = '(?<![A-Za-z0-9])' + [regex]::Escape($tok) + '(?![A-Za-z0-9])'
            foreach ($line in $raw) {
                $content = (@($line -split ':', 3))[-1]
                if ([regex]::IsMatch($content, $pattern)) { $anonLeaks.Add($line) }
            }
        }
        if ($anonLeaks.Count -gt 0) {
            Add-Failure 'vector5 anonymity: a runtime personal token leaked into tracked files' (($anonLeaks | ForEach-Object { ($_ -split ':', 3)[0..1] -join ':' }) -join $newLine)
        }
        if ($anonTokens.Count -gt 0) {
            Write-Host "vector5 (scanner anonymity): checked $($anonTokens.Count) runtime-derived token(s), zero literals stored"
        }
        else { Write-Host 'vector5 (scanner anonymity): NOT CHECKED (runtime identity unavailable)' }
    }
    # ---- -PrePush：推送前机械自检 ----
    if ($PrePush) {
        $status = (Invoke-Git @('status', '--porcelain', '--untracked-files=normal')).Lines
        if ($status.Count -gt 0) { Add-Failure 'pre-push: working tree is not clean' ($status -join $newLine) }

        $mainRef = Invoke-Git @('rev-parse', '--verify', '--quiet', 'refs/heads/main')
        if ($mainRef.ExitCode -ne 0) { Add-Failure 'pre-push: no local main branch' '' }

        $branch = (Invoke-Git @('rev-parse', '--abbrev-ref', 'HEAD')).Lines
        $head = (Invoke-Git @('rev-parse', '--short', 'HEAD')).Lines
        Write-Host "pre-push: HEAD = $($branch -join '') @ $($head -join '')"

        $upstream = Invoke-Git @('rev-parse', '--abbrev-ref', '--symbolic-full-name', '@{u}')
        if ($upstream.ExitCode -eq 0 -and $upstream.Lines.Count -gt 0) {
            $range = $upstream.Lines[0] + '..HEAD'
            foreach ($rev in ((Read-DocGit @('rev-list', $range)) -split '\n')) {
                if (!$rev) { continue }
                $raw = (Read-DocGit @('diff-tree', '--root', '-m', '-r', '--no-renames', '--diff-filter=AMT',
                    '--no-commit-id', '--raw', '--no-abbrev', '-z', $rev)).Split([char]0)
                for ($i = 0; $i -lt $raw.Length - 1; $i += 2) {
                    $meta = $raw[$i].Split([char]' ')
                    if ($meta[1] -in '100644', '100755') { Test-DocFile $raw[$i + 1] $meta[3] $rev }
                }
            }
            $ahead = (Invoke-Git @('log', '--oneline', $range)).Lines
            Write-Host "pre-push: commits ahead of $($upstream.Lines[0]): $($ahead.Count)"
            foreach ($line in $ahead) { Write-Host "  $line" }
        }
        else {
            Write-Host 'pre-push: no upstream configured; report all local commits manually'
        }

        $tags = Select-Unique ((Invoke-Git @('tag', '--list')).Lines)
        Write-Host "pre-push: local tags = $($tags.Count)"
        if ($tags.Count -gt 0) {
            Write-Host ('  ' + ($tags -join ', '))
            Write-Host '  note: pushing a tag triggers Release CI; confirm the tag set is deliberate'
        }
        Write-Host 'pre-push: mechanical self-check ran'
    }

    if ($knownHits.Count -gt 0) {
        Write-Host ''
        Write-Host 'KNOWN HISTORY DEBT (accepted, not failing this run):'
        foreach ($hit in ($knownHits | Sort-Object -Unique)) { Write-Host "  [known-debt] $hit" }
        Write-Host '  decision: history/tag rewrite requires separate maintainer authorization (AGENTS.md: append-only)'
    }

    if ($failures.Count -gt 0) {
        Write-Host ''
        Write-Host 'PRIVACY AUDIT FAILED:'
        foreach ($failure in $failures) { Write-Host "- $failure" }
        exit 1
    }

    Write-Host ''
    Write-Host 'PRIVACY AUDIT CLEAN'
    exit 0
}
finally {
    Pop-Location
}
