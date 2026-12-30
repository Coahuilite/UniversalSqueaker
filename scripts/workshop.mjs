import fs from 'node:fs';
import path from 'node:path';
import { marked } from 'marked';
import { repoRoot } from './us-script-support.mjs';

function publicHttpsUrl(href, kind) {
  if (!/^https:\/\/[^\s[\]]+$/i.test(href) || new URL(href).username || new URL(href).password)
    throw new Error('Workshop ' + kind + ' need a public HTTPS URL.');
  return href;
}

function render(tokens) {
  return tokens.map(t => {
    const body = () => render(t.tokens);
    switch (t.type) {
      case 'space': return '';
      case 'br': return '\n';
      case 'hr': return '[hr][/hr]\n\n';
      case 'text':
      case 'escape':
      case 'codespan':
        if (t.tokens) return body();
        if (/\[\/?[\w*]+(?:=[^\]]*)?\]/.test(t.text)) throw new Error('Unexpected markup in plain text: ' + t.text);
        // A closing punctuation mark followed immediately by Han text can
        // leave CommonMark emphasis in a plain text token. Keep code literal.
        return t.type === 'text'
          ? t.text.replace(/\*\*([^*\n]+[！？。，：])\*\*(?=\p{Script=Han})/gu, '[b]$1[/b]')
          : t.text;
      case 'heading':
        if (t.depth > 3) throw new Error('Steam supports heading levels 1–3.');
        return '[h' + t.depth + ']' + body() + '[/h' + t.depth + ']\n';
      case 'paragraph': return body() + '\n\n';
      case 'strong': return '[b]' + body() + '[/b]';
      case 'em': return '[i]' + body() + '[/i]';
      case 'link':
        return '[url=' + publicHttpsUrl(t.href, 'links') + ']' + body() + '[/url]';
      case 'image':
        return '[img]' + publicHttpsUrl(t.href, 'images') + '[/img]';
      case 'list': {
        const tag = t.ordered ? 'olist' : 'list';
        const rows = t.items.map(item => {
          if (item.task || item.tokens.some(x => x.type === 'list')) throw new Error('Use a flat Workshop list.');
          return '[*]' + render(item.tokens).trim();
        });
        return '[' + tag + ']\n' + rows.join('\n') + '\n[/' + tag + ']\n\n';
      }
      default: throw new Error('Unsupported Workshop Markdown: ' + t.type);
    }
  }).join('');
}

// Keep the public release intact. Only player-facing sections go into Steam change notes.
function changes(notes, version) {
  const blocks = { 'zh-CN': [], en: [] };
  let lang, include;
  for (const t of marked.lexer(notes)) {
    if (t.type === 'heading' && t.depth === 2) {
      lang = { English: 'en', 中文: 'zh-CN', 简体中文: 'zh-CN' }[t.text];
      include = false;
    }
    if (!lang) continue;
    if (t.type === 'heading' && t.depth === 3) {
      include = /^(what['’]s (new|in )|changes\b|fixes\b|improvements\b|new features\b|更新内容|新增功能|问题修复|改进|修复|从 RC\d+ 到正式版|[\d.]+ 首发功能)/i.test(t.text);
      if (!include) console.log('[GitHub only] ' + t.text);
    }
    if (include && t.type !== 'hr') blocks[lang].push(t);
  }
  for (const [key, tokens] of Object.entries(blocks)) {
    if (!tokens.some(t => t.type === 'list' || t.type === 'paragraph')) throw new Error('Missing release changes for ' + key);
    blocks[key] = '[b]Universal Squeaker ' + version + '[/b]\n\n' + render(tokens).trim();
  }
  return blocks;
}

export function writeWorkshop(directory, notes, version) {
  const description = suffix => render(marked.lexer(fs.readFileSync(
    path.join(repoRoot, 'docs/workshop/description' + suffix + '.md'), 'utf8'))).trim();
  const Description = { 'zh-CN': description('.zh-CN'), en: description('') };
  const Changelog = changes(notes, version);
  fs.mkdirSync(directory);
  for (const [kind, languages] of Object.entries({ Description, Changelog })) {
    const write = (suffix, text) => fs.writeFileSync(path.join(directory, kind + suffix + '.bbcode.txt'), text + '\n', { flag: 'wx' });
    for (const [lang, text] of Object.entries(languages)) write('.' + lang, text);
    const title = languages.en.split('\n')[0] + '\n';
    const english = title.startsWith('[h1]') && languages['zh-CN'].startsWith(title)
      ? languages.en.slice(title.length) : languages.en;
    write('', languages['zh-CN'] + '\n\n[hr][/hr]\n\n' + english);
  }
}
