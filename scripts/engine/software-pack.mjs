import fs from 'node:fs';
import path from 'node:path';
import { inspectZipContainerMetadata, readAndValidateZipBuffer } from './archive.mjs';
import { scanBinaryBufferForPrivacy, scanTextForPrivacy } from './privacy-core.mjs';

export function isPeBinary(buf) {
  if (!Buffer.isBuffer(buf) || buf.length < 0x40) return false;
  if (buf[0] !== 0x4d || buf[1] !== 0x5a) return false; // 'MZ'
  const peOff = buf.readUInt32LE(0x3c);
  if (peOff + 24 > buf.length) return false;
  return buf.readUInt32LE(peOff) === 0x00004550; // 'PE\0\0'
}

export function extractPeCodeViewRsdsPaths(buf) {
  if (!isPeBinary(buf)) return [];
  const peOff = buf.readUInt32LE(0x3c);
  const numSections = buf.readUInt16LE(peOff + 6);
  const optHeaderSize = buf.readUInt16LE(peOff + 20);
  const optOff = peOff + 24;
  if (optOff + optHeaderSize > buf.length) return [];
  const magic = buf.readUInt16LE(optOff);
  const dataDirOff = magic === 0x10b ? optOff + 96 : magic === 0x20b ? optOff + 112 : -1;
  if (dataDirOff < 0 || dataDirOff + 56 > buf.length) return [];

  // DataDirectory[6] = IMAGE_DIRECTORY_ENTRY_DEBUG
  const debugRva = buf.readUInt32LE(dataDirOff + 6 * 8);
  const debugSize = buf.readUInt32LE(dataDirOff + 6 * 8 + 4);
  if (debugRva === 0 || debugSize === 0) return [];

  const sectionsOff = optOff + optHeaderSize;
  const sections = [];
  for (let i = 0; i < numSections; i += 1) {
    const s = sectionsOff + i * 40;
    if (s + 40 > buf.length) break;
    sections.push({
      virtualSize: buf.readUInt32LE(s + 8),
      virtualAddress: buf.readUInt32LE(s + 12),
      rawSize: buf.readUInt32LE(s + 16),
      rawPtr: buf.readUInt32LE(s + 20),
    });
  }
  const rvaToOffset = (rva) => {
    for (const sec of sections) {
      const span = Math.max(sec.virtualSize, sec.rawSize);
      if (rva >= sec.virtualAddress && rva < sec.virtualAddress + span) {
        const off = sec.rawPtr + (rva - sec.virtualAddress);
        return off < buf.length ? off : -1;
      }
    }
    return -1;
  };

  const debugOff = rvaToOffset(debugRva);
  if (debugOff < 0) return [];

  const paths = [];
  const count = Math.floor(debugSize / 28);
  for (let i = 0; i < count; i += 1) {
    const e = debugOff + i * 28;
    if (e + 28 > buf.length) break;
    const type = buf.readUInt32LE(e + 12);
    const sizeOfData = buf.readUInt32LE(e + 16);
    const ptrRaw = buf.readUInt32LE(e + 24);
    if (type !== 2 || sizeOfData < 24 || ptrRaw === 0 || ptrRaw + sizeOfData > buf.length) continue;
    const sig = buf.subarray(ptrRaw, ptrRaw + 4).toString('ascii');
    if (sig === 'RSDS') {
      const end = buf.indexOf(0, ptrRaw + 24);
      const limit = end > 0 && end < ptrRaw + sizeOfData ? end : ptrRaw + sizeOfData;
      paths.push(buf.subarray(ptrRaw + 24, limit).toString('utf8'));
    }
  }
  return paths;
}

function auditPublicEntryBytes(entryName, data, entryLabel, nestedZipCheck, violations, zipDepth = 0, maxZipDepth = 4) {
  if (nestedZipCheck && /\.zip$/i.test(entryName)) {
    if (zipDepth >= maxZipDepth) {
      violations.push(`${entryLabel}: nested ZIP depth limit (${maxZipDepth}) exceeded`);
      return;
    }
    const nested = auditPublicArchiveBytes(data, {
      expectedExactFiles: null,
      nestedZipCheck: true,
      label: entryLabel,
      maxZipDepth,
      _zipDepth: zipDepth + 1,
    });
    violations.push(...nested.violations);
    return;
  }

  if (isPeBinary(data)) {
    const rsds = extractPeCodeViewRsdsPaths(data);
    for (const p of rsds) {
      for (const rule of scanTextForPrivacy(p)) {
        violations.push(`${entryLabel}: PE CodeView RSDS hit ${rule} (path withheld)`);
      }
    }
    const binHits = scanBinaryBufferForPrivacy(data, entryLabel, false);
    violations.push(...binHits);
    return;
  }

  if (/\.png$/i.test(entryName)) {
    const pngHits = scanBinaryBufferForPrivacy(data, entryLabel, true);
    violations.push(...pngHits);
    return;
  }

  // Non-PE text entries: reuse privacy-core.mjs full text rules (single source of truth).
  if (!data.includes(0)) {
    const text = data.toString('utf8');
    for (const rule of scanTextForPrivacy(text)) {
      violations.push(`${entryLabel}: text privacy hit ${rule}`);
    }
  } else {
    const binHits = scanBinaryBufferForPrivacy(data, entryLabel, false);
    violations.push(...binHits);
  }
}

export function auditPublicArchiveBytes(zipBuffer, {
  expectedExactFiles = null,
  nestedZipCheck = true,
  label = 'public.zip',
  maxZipDepth = 4,
  _zipDepth = 0,
} = {}) {
  const entries = readAndValidateZipBuffer(zipBuffer);
  const container = inspectZipContainerMetadata(zipBuffer);
  const fileEntries = entries.filter((e) => !e.isDirectory);
  const violations = [];

  if (container.unreferencedBytes > 0) {
    violations.push(`${label}: unexpected unreferenced bytes outside ZIP records (${container.unreferencedBytes} byte(s))`);
  }
  if (container.archiveComment.length > 0) {
    violations.push(...scanBinaryBufferForPrivacy(container.archiveComment, `${label} (archive comment)`, false));
  }
  for (const extra of container.entryExtras) {
    if (extra.localExtra.length > 0) {
      violations.push(...scanBinaryBufferForPrivacy(extra.localExtra, `${label}!${extra.name} (local extra)`, false));
    }
    if (extra.centralExtra.length > 0) {
      violations.push(...scanBinaryBufferForPrivacy(extra.centralExtra, `${label}!${extra.name} (central extra)`, false));
    }
    if (extra.centralComment.length > 0) {
      violations.push(...scanBinaryBufferForPrivacy(extra.centralComment, `${label}!${extra.name} (comment)`, false));
    }
  }
  for (const entry of entries) {
    for (const rule of scanTextForPrivacy(entry.name)) {
      violations.push(`${label}!${entry.name}: entry name privacy hit ${rule}`);
    }
  }

  if (expectedExactFiles) {
    const actual = fileEntries.map((e) => e.name).sort();
    const expected = [...expectedExactFiles].sort();
    if (JSON.stringify(actual) !== JSON.stringify(expected)) {
      const extra = actual.filter((x) => !expected.includes(x));
      const missing = expected.filter((x) => !actual.includes(x));
      violations.push(`${label}: closed manifest mismatch (extra=[${extra.join(', ')}], missing=[${missing.join(', ')}])`);
    }
  }

  for (const entry of fileEntries) {
    auditPublicEntryBytes(entry.name, entry.data, `${label}!${entry.name}`, nestedZipCheck, violations, _zipDepth, maxZipDepth);
  }

  return { ok: violations.length === 0, entryCount: fileEntries.length, violations };
}

export function auditPublicDirectoryBytes(dirPath, label = 'stage', { maxZipDepth = 4 } = {}) {
  const absDir = path.resolve(dirPath);
  const violations = [];
  let entryCount = 0;
  const walk = (cur) => {
    for (const entry of fs.readdirSync(cur, { withFileTypes: true }).sort((a, b) => a.name.localeCompare(b.name))) {
      const full = path.join(cur, entry.name);
      if (entry.isDirectory()) {
        walk(full);
      } else if (entry.isFile()) {
        entryCount += 1;
        const rel = path.relative(absDir, full).replace(/\\/g, '/');
        auditPublicEntryBytes(rel, fs.readFileSync(full), `${label}/${rel}`, true, violations, 0, maxZipDepth);
      }
    }
  };
  walk(absDir);
  return { ok: violations.length === 0, entryCount, violations };
}
