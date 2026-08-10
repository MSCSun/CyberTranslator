import { fileURLToPath } from 'node:url';

const defaultConfig = fileURLToPath(new URL('../config/selectors.json', import.meta.url));

export function parseArgs(argv) {
  const args = {
    payload: null,
    api: process.env.CYBER_API_BASE || 'http://localhost:5226',
    token: process.env.CYBER_ACCESS_TOKEN || null,
    novel: null,
    chapters: null,
    headless: false,
    dryRun: false,
    pause: false,
    cdp: process.env.QIMAO_CDP_URL || null,
    browser: process.env.QIMAO_BROWSER || 'auto',
    config: defaultConfig
  };

  for (let i = 2; i < argv.length; i++) {
    const a = argv[i];
    const next = argv[i + 1];
    if (a === '--payload' && next) { args.payload = next; i++; }
    else if (a === '--api' && next) { args.api = next; i++; }
    else if (a === '--token' && next) { args.token = next; i++; }
    else if (a === '--novel' && next) { args.novel = next; i++; }
    else if (a === '--chapters' && next) { args.chapters = next.split(',').map(s => s.trim()).filter(Boolean); i++; }
    else if (a === '--config' && next) { args.config = next; i++; }
    else if (a === '--cdp' && next) { args.cdp = next; i++; }
    else if (a === '--browser' && next) { args.browser = next; i++; }
    else if (a === '--headless') args.headless = true;
    else if (a === '--dry-run') args.dryRun = true;
    else if (a === '--pause') args.pause = true;
  }

  return args;
}
