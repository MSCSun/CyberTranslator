const FULL_WIDTH_INDENT = '\u3000\u3000';

function normalizeParagraphs(text: string): string[] {
  return text
    .replace(/\r\n/g, '\n')
    .trim()
    .split(/\n+/)
    .map(line => line.trim())
    .filter(line => line.length > 0)
    .map(line => line.replace(/\*\*/g, ''));
}

function withParagraphIndent(line: string): string {
  if (/^[\s\u3000]/.test(line)) return line;
  return `${FULL_WIDTH_INDENT}${line}`;
}

/** 纯文本：段间空行 + 段首全角缩进，适合粘贴到番茄等富文本编辑器 */
export function formatTextForFanqieCopy(text?: string): string {
  if (!text?.trim()) return '';
  return normalizeParagraphs(text).map(withParagraphIndent).join('\n\n');
}

function escapeHtml(text: string): string {
  return text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

/** HTML：每段一个 p 标签，便于编辑器识别段落 */
export function formatHtmlForFanqieCopy(text?: string): string {
  if (!text?.trim()) return '';
  return normalizeParagraphs(text)
    .map(withParagraphIndent)
    .map(p => `<p>${escapeHtml(p)}</p>`)
    .join('');
}

export async function copyTextForFanqieEditor(text?: string): Promise<boolean> {
  const plain = formatTextForFanqieCopy(text);
  if (!plain) return false;

  const html = formatHtmlForFanqieCopy(text);
  if (typeof ClipboardItem !== 'undefined' && navigator.clipboard?.write) {
    await navigator.clipboard.write([
      new ClipboardItem({
        'text/plain': new Blob([plain], { type: 'text/plain' }),
        'text/html': new Blob([html], { type: 'text/html' })
      })
    ]);
    return true;
  }

  if (navigator.clipboard?.writeText) {
    await navigator.clipboard.writeText(plain);
    return true;
  }

  return fallbackCopy(plain);
}

function fallbackCopy(text: string): boolean {
  const ta = document.createElement('textarea');
  ta.value = text;
  ta.style.position = 'fixed';
  ta.style.left = '-9999px';
  document.body.appendChild(ta);
  ta.select();
  const ok = document.execCommand('copy');
  document.body.removeChild(ta);
  return ok;
}
