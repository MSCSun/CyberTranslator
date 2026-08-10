/** 清理模型输出中的思考过程、润色标记等非正文内容 */
export function stripGeneratedMeta(text: string): string {
  if (!text) return '';

  let cleaned = text;
  const thinkBlock = new RegExp('<' + 'think>[\\s\\S]*?</' + 'think>', 'gi');
  const redactedBlock = new RegExp('<' + 'redacted_thinking>[\\s\\S]*?</' + 'redacted_thinking>', 'gi');

  cleaned = cleaned.replace(thinkBlock, '');
  cleaned = cleaned.replace(redactedBlock, '');
  cleaned = cleaned.replace(/```think[\s\S]*?```/gi, '');
  cleaned = cleaned.replace(
    /^\s*(思考过程|思考|分析|推理|创作说明|写作思路)[:：][\s\S]*?(?=\n\s*(?:正文|小说正文|润色|第[一二三四五六七八九十\d]+章|[「"“])|$)/gim,
    ''
  );
  cleaned = cleaned.replace(/^\s*(正文|小说正文)[:：]\s*/gim, '');

  const polishMarkers = ['润色后正文', '润色版', '润色后', '修订后正文', '修改后正文', '最终正文', '成稿', '定稿'];
  for (const marker of polishMarkers) {
    const idx = cleaned.toLowerCase().lastIndexOf(marker.toLowerCase());
    if (idx < 0) continue;
    const after = cleaned.slice(idx + marker.length).replace(/^[:：\s\r\n]+/, '');
    if (after.length >= 200) {
      cleaned = after;
      break;
    }
  }

  return cleaned.trim();
}

/**
 * 短篇「模型交互」面板：保留请求参数与 Prompt，只清洗【模型输出】之后的思考/标记。
 */
export function stripGeneratedMetaKeepPrompt(text: string): string {
  if (!text) return '';
  const marker = '【模型输出】';
  const parts = text.split(marker);
  if (parts.length === 1) return text;
  const head = parts[0] + marker;
  const body = parts
    .slice(1)
    .map((segment, i) => {
      const cleaned = stripGeneratedMeta(segment);
      return i === 0 ? cleaned : marker + '\n' + cleaned;
    })
    .join('\n');
  return (head + '\n' + body).trim();
}
