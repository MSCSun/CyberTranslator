import path from 'node:path';
import {
  clickByTexts,
  dismissBlockingDialogs,
  fillEditor,
  fillFirstSelector,
  gotoAndWait,
  buildUrl,
  openLongNovelBook,
  waitForAnyText,
  waitForEditorReady,
  isChapterEditorUrl
} from './dom.mjs';

/** 进入七猫 book-upload 新建章节编辑页 */
async function openChapterEditor(page, config, payload) {
  const flow = config.longNovel;
  const base = config.baseUrl.replace(/\/$/, '');
  const bookId = payload.qimaoBookId;

  if (isChapterEditorUrl(page.url(), flow)) {
    console.log(`  → 已在编辑页：${page.url()}`);
    return;
  }

  // 有 bookId 时直达 book-upload（每章都适用，避免停在 book-manage）
  if (bookId && flow.newChapterPathTemplate) {
    const uploadUrl = buildUrl(base, flow.newChapterPathTemplate, { bookId });
    console.log(`  → 打开新建章节页：${uploadUrl}`);
    await gotoAndWait(page, uploadUrl, config);
    if (isChapterEditorUrl(page.url(), flow)) return;
  }

  console.log('  → 进入作品…');
  await openLongNovelBook(page, config, payload);
  await dismissBlockingDialogs(page);

  if (isChapterEditorUrl(page.url(), flow)) return;

  console.log(`  → 点击新建章节（当前 ${page.url()}）…`);
  const clicked = await clickByTexts(page, flow.newChapterButtonText, {
    timeout: config.timeouts?.actionMs ?? 30000
  });
  console.log(`  → 已点击：${clicked}`);
  await page.waitForURL(/book-upload/i, { timeout: 20000 });
  await page.waitForLoadState('networkidle', { timeout: 15000 }).catch(() => {});
  await page.waitForTimeout(config.editorPageWaitMs ?? flow.editorPageWaitMs ?? 6000);
}

export async function publishChapterLongNovel(page, config, payload, chapter) {
  const flow = config.longNovel;

  await openChapterEditor(page, config, payload);
  await waitForEditorReady(page, flow, config);

  console.log(`  → 编辑页就绪：${page.url()}`);
  await fillFirstSelector(page, flow.titleInputSelectors, chapter.title, flow);
  await fillEditor(page, flow.contentEditorSelectors, chapter.content);

  if (payload.dryRun) {
    console.log(`[dry-run] 长篇 第${chapter.chapterNumber}章 已填入，跳过存草稿`);
    return;
  }

  console.log('  → 点击存草稿…');
  await clickByTexts(page, flow.saveDraftButtonText, { timeout: config.timeouts?.actionMs ?? 30000 });
  const ok = await waitForAnyText(page, flow.successText, config.timeouts?.afterSaveMs ?? 8000);
  if (!ok) {
    console.warn(`第${chapter.chapterNumber}章：未检测到成功提示，请人工确认是否已存草稿`);
  }
}

export async function publishChapterShortStory(page, config, payload, chapter) {
  const flow = config.shortStory;
  const base = config.baseUrl.replace(/\/$/, '');
  const storyId = payload.qimaoBookId;
  let url = base;
  if (storyId && flow.editorPathTemplate) {
    url = buildUrl(base, flow.editorPathTemplate, { storyId });
  }

  await gotoAndWait(page, url, config);
  await waitForEditorReady(page, flow, config);

  const title = chapter.title || payload.novelTitle;
  await fillFirstSelector(page, flow.titleInputSelectors, title, flow);
  await fillEditor(page, flow.contentEditorSelectors, chapter.content);

  if (payload.dryRun) {
    console.log('[dry-run] 短篇已填入，跳过存草稿');
    return;
  }

  await clickByTexts(page, flow.saveDraftButtonText, { timeout: config.timeouts?.actionMs ?? 30000 });
  const ok = await waitForAnyText(page, flow.successText, config.timeouts?.afterSaveMs ?? 8000);
  if (!ok) {
    console.warn('短篇：未检测到成功提示，请人工确认是否已存草稿');
  }
}

export async function runPublishJob(page, config, payload, { dryRun = false } = {}) {
  const job = { ...payload, dryRun };
  const isShort = job.contentKind === 1 || job.fictionFormat === 1;
  const chapters = job.chapters || [];

  if (!chapters.length) throw new Error('载荷中没有章节');

  console.log(`开始发布：${job.novelTitle}，${chapters.length} 章，模式=${isShort ? '短篇' : '长篇'}`);

  for (let i = 0; i < chapters.length; i++) {
    const ch = chapters[i];
    console.log(`[${i + 1}/${chapters.length}] 第${ch.chapterNumber}章 ${ch.title}（约 ${ch.wordCount} 字）`);
    try {
      if (isShort) {
        await publishChapterShortStory(page, config, job, ch);
      } else {
        await publishChapterLongNovel(page, config, job, ch);
      }
      console.log('  ✓ 完成');
    } catch (err) {
      const shot = path.join(process.cwd(), `qimao-error-ch${ch.chapterNumber}-${Date.now()}.png`);
      await page.screenshot({ path: shot, fullPage: true }).catch(() => {});
      console.error(`  ✗ 失败：${err.message}`);
      console.error(`  截图：${shot}`);
      console.error(`  当前 URL：${page.url()}`);
      throw err;
    }
    await page.waitForTimeout(1200);
  }
}
