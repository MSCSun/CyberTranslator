/**
 * 在页面中按候选选择器或按钮文案定位元素。
 */

function escapeRegExp(text) {
  return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function* searchRoots(page) {
  yield page;
  for (const frame of page.frames()) {
    if (frame !== page.mainFrame()) yield frame;
  }
}

async function findVisibleInRoots(page, selectors) {
  for (const root of searchRoots(page)) {
    for (const sel of selectors) {
      const loc = root.locator(sel).first();
      if ((await loc.count()) && (await loc.isVisible().catch(() => false))) {
        return loc;
      }
    }
  }
  return null;
}

export async function findTitleInput(page, flow) {
  const placeholders = flow.titlePlaceholderPatterns ?? ['章节标题', '标题', '章名', '请输入'];
  for (const root of searchRoots(page)) {
    for (const ph of placeholders) {
      const re = new RegExp(escapeRegExp(ph));
      const loc = root.getByPlaceholder(re).first();
      if ((await loc.count()) && (await loc.isVisible().catch(() => false))) return loc;
    }
    for (const sel of flow.titleInputSelectors ?? []) {
      const loc = root.locator(sel).first();
      if ((await loc.count()) && (await loc.isVisible().catch(() => false))) return loc;
    }
    const labelInput = root.locator('label').filter({ hasText: /章节标题|章节名|标题/ }).locator('..').locator('input').first();
    if ((await labelInput.count()) && (await labelInput.isVisible().catch(() => false))) return labelInput;
  }
  return null;
}

export function isChapterEditorUrl(url, flow = {}) {
  if (/book-manage/i.test(url)) return false;
  const patterns = flow.editorUrlPatterns ?? ['book-upload'];
  return patterns
    .filter(p => !/manage/i.test(String(p)))
    .some(p => new RegExp(p, 'i').test(url));
}

export function isBookManageUrl(url) {
  return /book-manage/i.test(url);
}

export function buildUrl(base, template, vars = {}) {
  let path = template;
  for (const [key, value] of Object.entries(vars)) {
    path = path.replaceAll(`{${key}}`, encodeURIComponent(String(value ?? '')));
  }
  return `${base.replace(/\/$/, '')}${path.startsWith('/') ? path : `/${path}`}`;
}

export async function isWorksBackendReady(page) {
  const signals = ['我的作品', '作品管理', '创建作品', '新书', '写作', '作者中心'];
  for (const s of signals) {
    const loc = page.getByText(s).first();
    if ((await loc.count()) && (await loc.isVisible().catch(() => false))) return true;
  }
  if (await page.locator('a[href*="book_id"], a[href*="/book/"]').count()) return true;
  return false;
}

async function isBrowserBlockPage(page) {
  const block = page.getByText(/浏览器版本不兼容|浏览器版本过低/).first();
  if (!(await block.count())) return false;
  if (!(await block.isVisible().catch(() => false))) return false;

  // 首页能正常显示时，DOM 里可能仍有「不兼容」残留文案，不能误报
  if (await isWorksBackendReady(page)) {
    console.log('  → 页面含作家后台内容，忽略「不兼容」文案误报');
    return false;
  }

  const text = (await page.locator('body').innerText().catch(() => '')).trim();
  return /浏览器版本不兼容|浏览器版本过低/.test(text) && text.length < 800;
}

export async function gotoAndWait(page, url, config) {
  const navigationMs = config.timeouts?.navigationMs ?? 60000;
  const current = page.url();
  const targetIndex = /\/front\/index/i.test(url);
  const alreadyOnIndex = targetIndex && /\/front\/index/i.test(current);

  if (alreadyOnIndex && (await isWorksBackendReady(page))) {
    console.log(`  → 已在作家首页，跳过重复跳转：${current}`);
    await dismissBlockingDialogs(page);
    await waitForWorksIndex(page, config);
    return;
  }

  console.log(`  → 打开: ${url}`);
  await page.goto(url, { waitUntil: 'domcontentloaded', timeout: navigationMs });
  await page.waitForLoadState('networkidle', { timeout: 15000 }).catch(() => {});
  await dismissBlockingDialogs(page);

  if (targetIndex) {
    await waitForWorksIndex(page, config);
  }
}

export async function waitForWorksIndex(page, config) {
  const waitMs = config.indexPageWaitMs ?? 3500;
  console.log(`  → 等待首页渲染（${waitMs}ms）…`);
  await page.waitForTimeout(waitMs);
  await ensureLoggedIn(page);

  const hints = ['我的作品', '作品管理', '创建作品', '新书'];
  for (const h of hints) {
    if (await page.getByText(h).count()) {
      console.log(`  → 首页就绪（检测到「${h}」）`);
      return;
    }
  }
  console.log(`  → 首页 URL：${page.url()}（未匹配到固定文案，继续尝试查找作品）`);
}

export async function ensureLoggedIn(page) {
  const url = page.url();
  if (/login|passport|signin/i.test(url)) {
    throw new Error('当前在登录页，登录态已失效。请重新执行：npm run login');
  }

  const loginBtn = page.getByRole('button', { name: /登录|扫码/ });
  const onIndex = /\/front\/index/i.test(url);
  if (onIndex && (await loginBtn.count()) && (await loginBtn.first().isVisible().catch(() => false))) {
    throw new Error('首页要求重新登录。请执行：npm run login（用 Edge 登录七猫后再 publish）');
  }
}

export async function clickByTexts(page, texts, { timeout = 15000 } = {}) {
  const deadline = Date.now() + timeout;

  while (Date.now() < deadline) {
    for (const text of texts) {
      const re = new RegExp(escapeRegExp(text));

      for (const role of ['button', 'link']) {
        const loc = page.getByRole(role, { name: re });
        const count = await loc.count();
        for (let i = 0; i < count; i++) {
          const item = loc.nth(i);
          if (await item.isVisible().catch(() => false)) {
            await item.scrollIntoViewIfNeeded().catch(() => {});
            await item.click({ timeout: 8000 });
            return `${role}:${text}`;
          }
        }
      }

      const clickable = page.locator(
        'button, a, [role="button"], .el-button, .ant-btn, .btn, [class*="button"]'
      ).filter({ hasText: re });
      const clickableCount = await clickable.count();
      for (let i = 0; i < clickableCount; i++) {
        const item = clickable.nth(i);
        if (await item.isVisible().catch(() => false)) {
          await item.scrollIntoViewIfNeeded().catch(() => {});
          await item.click({ timeout: 8000 });
          return `clickable:${text}`;
        }
      }
    }

    await page.waitForTimeout(500);
  }

  throw new Error(`未找到可点击元素（当前页 ${page.url()}），尝试过：${texts.join(' / ')}`);
}

export async function waitForEditorReady(page, flow, config) {
  const timeout = config.timeouts?.actionMs ?? 30000;
  const settleMs = config.editorPageWaitMs ?? flow.editorPageWaitMs ?? 6000;
  const urlPatterns = (flow.editorUrlPatterns ?? ['book-upload', 'chapter', 'edit', 'upload']).map(
    p => (p instanceof RegExp ? p : new RegExp(p, 'i'))
  );
  const start = Date.now();
  let loggedUrl = false;

  while (Date.now() - start < timeout) {
    const url = page.url();
    const urlLooksLikeEditor = urlPatterns.some(p => p.test(url));

    if (urlLooksLikeEditor && !loggedUrl) {
      console.log(`  → 已进入编辑相关页：${url}`);
      console.log(`  → 等待编辑区渲染（最多 ${settleMs}ms）…`);
      loggedUrl = true;
      await page.waitForTimeout(Math.min(settleMs, 2000));
    }

    const titleLoc = await findTitleInput(page, flow);
    if (titleLoc && urlLooksLikeEditor) {
      console.log('  → 检测到章节标题输入框');
      return;
    }

    const editorLoc = await findVisibleInRoots(page, flow.contentEditorSelectors ?? []);
    if (editorLoc && urlLooksLikeEditor) {
      console.log('  → 检测到正文编辑区');
      return;
    }

    if (/book-upload/i.test(url)) {
      await page.waitForLoadState('networkidle', { timeout: 3000 }).catch(() => {});
    }

    await page.waitForTimeout(500);
  }

  throw new Error(
    `章节编辑页未就绪（当前 ${page.url()}）。` +
      '已到达 book-upload 但未找到标题/正文框。请用 npm run codegen 在编辑页录制选择器，更新 config/selectors.json'
  );
}

export async function tryOpenBookByName(page, bookName, { timeout = 15000 } = {}) {
  if (!bookName) return false;

  const re = new RegExp(escapeRegExp(bookName));
  const candidates = [
    page.getByRole('link', { name: re }),
    page.locator('a').filter({ hasText: re }),
    page.locator('[class*="book"], [class*="novel"], [class*="work"], [class*="card"], li, tr, td')
      .filter({ hasText: re })
      .locator('a')
      .first(),
    page.locator('[class*="book"], [class*="novel"], [class*="work"], [class*="card"], li, tr, td')
      .filter({ hasText: re })
      .first(),
    page.getByText(re).first()
  ];

  for (const loc of candidates) {
    if (!(await loc.count())) continue;
    const target = loc.first();
    if (!(await target.isVisible().catch(() => false))) continue;

    await target.scrollIntoViewIfNeeded().catch(() => {});
    const beforeUrl = page.url();
    await target.click({ timeout: 10000 });
    await page.waitForLoadState('networkidle', { timeout: 10000 }).catch(() => {});
    await page.waitForTimeout(800);
    if (page.url() !== beforeUrl) return true;
    // 有些卡片点击后 URL 不变但出现弹层，也算成功
    if (await page.getByText(/新建章节|写新章节|章节管理|章节列表/).count()) return true;
  }

  return false;
}

export async function openLongNovelBook(page, config, payload) {
  const flow = config.longNovel ?? {};
  const base = config.baseUrl.replace(/\/$/, '');
  const bookId = payload.qimaoBookId;
  const bookName = payload.qimaoBookName || payload.novelTitle;
  const preferIndex = flow.preferWorksListFirst !== false;

  const listPaths = [
    config.worksListPath || '/front/index',
    ...(config.worksListFallbackPaths ?? [])
  ];

  // 七猫正确入口：先 /front/index 作品首页，再点进具体作品（勿直接拼 chapter_list URL）
  if (preferIndex) {
    for (const listPath of listPaths) {
      await gotoAndWait(page, buildUrl(base, listPath), config);

      if (bookId) {
        const idLoc = page.locator(`a[href*="${bookId}"], [data-book-id="${bookId}"], [data-id="${bookId}"]`).first();
        if ((await idLoc.count()) && (await idLoc.isVisible().catch(() => false))) {
          await Promise.all([
            page.waitForLoadState('networkidle', { timeout: 10000 }).catch(() => {}),
            idLoc.click({ timeout: 10000 })
          ]);
          console.log(`  → 已从首页点击作品（bookId=${bookId}）`);
          return;
        }
      }

      if (await tryOpenBookByName(page, bookName)) {
        console.log(`  → 已从首页点击作品：${bookName}`);
        return;
      }
    }
  }

  const pathTemplates = [
    ...(bookId && flow.bookChapterListPathTemplates?.length ? flow.bookChapterListPathTemplates : []),
    ...(bookId && flow.bookChapterListPathTemplate ? [flow.bookChapterListPathTemplate] : []),
    ...(bookId && flow.bookDetailPathTemplate ? [flow.bookDetailPathTemplate] : [])
  ];

  for (const template of pathTemplates) {
    const url = buildUrl(base, template, { bookId });
    console.log(`  → 首页未找到作品，尝试直达：${url}`);
    await gotoAndWait(page, url, config);
    if (await pageContainsBookContext(page, bookName, bookId)) {
      console.log(`  → 已进入作品页（bookId=${bookId}）`);
      return;
    }
  }

  if (!preferIndex) {
    for (const listPath of listPaths) {
      await gotoAndWait(page, buildUrl(base, listPath), config);

      if (bookId) {
        const idLoc = page.locator(`a[href*="${bookId}"], [data-book-id="${bookId}"], [data-id="${bookId}"]`).first();
        if ((await idLoc.count()) && (await idLoc.isVisible().catch(() => false))) {
          await Promise.all([
            page.waitForLoadState('networkidle', { timeout: 10000 }).catch(() => {}),
            idLoc.click({ timeout: 10000 })
          ]);
          console.log(`  → 已通过 bookId 链接进入作品`);
          return;
        }
      }

      if (await tryOpenBookByName(page, bookName)) {
        console.log(`  → 已通过书名进入作品：${bookName}`);
        return;
      }
    }
  }

  throw new Error(
    `未在七猫首页找到作品「${bookName}」${bookId ? `（bookId=${bookId}）` : ''}。` +
      '请确认已登录且绑定书名与七猫列表一致；首页路径应为 /front/index。'
  );
}

async function pageContainsBookContext(page, bookName, bookId) {
  if (bookId) {
    const hrefHit = await page.locator(`a[href*="${bookId}"]`).count();
    if (hrefHit > 0) return true;
  }
  if (bookName) {
    const nameHit = await page.getByText(new RegExp(escapeRegExp(bookName))).count();
    if (nameHit > 0) return true;
  }
  return /chapter|manage|detail|book/i.test(page.url());
}

export async function fillFirstSelector(page, selectors, value, flow = {}) {
  const loc = (await findTitleInput(page, { titleInputSelectors: selectors, ...flow }))
    ?? await findVisibleInRoots(page, selectors);
  if (!loc) {
    throw new Error(
      `未找到标题输入框（当前 ${page.url()}），尝试过：${selectors.join(' / ')}。` +
        '请在 book-upload 页用 npm run codegen 录制正确选择器。'
    );
  }

  await loc.scrollIntoViewIfNeeded().catch(() => {});
  await loc.click({ timeout: 5000 });
  await loc.fill('');
  await loc.fill(value);
  return 'title-input';
}

export async function fillEditor(page, selectors, text) {
  const loc = await findVisibleInRoots(page, selectors);
  if (!loc) {
    throw new Error(`未找到正文编辑器（当前 ${page.url()}），尝试过：${selectors.join(' / ')}`);
  }

  await loc.scrollIntoViewIfNeeded().catch(() => {});
  await loc.click({ timeout: 5000 });
  const tag = await loc.evaluate(el => el.tagName.toLowerCase());
  if (tag === 'textarea' || tag === 'input') {
    await loc.fill(text);
    return 'textarea';
  }

  await page.evaluate(async t => {
    await navigator.clipboard.writeText(t);
  }, text);
  await page.keyboard.press(process.platform === 'darwin' ? 'Meta+V' : 'Control+V');
  return 'contenteditable';
}

export async function waitForAnyText(page, texts, timeout = 8000) {
  const start = Date.now();
  while (Date.now() - start < timeout) {
    for (const t of texts) {
      if (await page.getByText(new RegExp(escapeRegExp(t))).count()) return t;
    }
    await page.waitForTimeout(400);
  }
  return null;
}

export async function dismissBlockingDialogs(page) {
  const dismissTexts = ['知道了', '我知道了', '关闭', '取消', '跳过', '下次再说', '暂不', '同意'];
  for (const t of dismissTexts) {
    try {
      const btn = page.getByRole('button', { name: new RegExp(`^${escapeRegExp(t)}$`) }).first();
      if (await btn.isVisible({ timeout: 500 })) {
        await btn.click({ timeout: 2000 });
      }
    } catch { /* ignore */ }
  }

  // 仅当整页真的是拦截页时才报错（首页正常时不误报）
  if (await isBrowserBlockPage(page)) {
    throw new Error(
      '七猫显示「浏览器版本不兼容」拦截页，无法继续。\n' +
        '请执行 npm run login，用弹出的原生 Edge 登录后再 publish。'
    );
  }
}
