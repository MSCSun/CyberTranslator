import { readFile } from 'node:fs/promises';

export async function loadPayload(args) {
  if (args.payload) {
    const raw = await readFile(args.payload, 'utf8');
    return JSON.parse(raw);
  }

  if (!args.novel || !args.chapters?.length) {
    throw new Error('请提供 --payload <file.json> 或 --novel <id> --chapters <id1,id2> --token <jwt>');
  }
  if (!args.token) {
    throw new Error('远程拉取章节需要 --token 或环境变量 CYBER_ACCESS_TOKEN');
  }

  const res = await fetch(`${args.api.replace(/\/$/, '')}/api/novel/${args.novel}/qimao/browser-publish-payload`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${args.token}`
    },
    body: JSON.stringify({ chapterIds: args.chapters })
  });

  if (!res.ok) {
    const text = await res.text();
    throw new Error(`拉取发布载荷失败 HTTP ${res.status}: ${text.slice(0, 300)}`);
  }

  return res.json();
}
