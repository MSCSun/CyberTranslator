/** 产品对外文案 — 登录页、侧栏、页面标题保持一致 */
export const APP_BRAND = {
  name: 'PeaceTalk',
  mark: 'PT',
  /** 侧栏短副标 */
  shortTagline: 'AI 翻译与写作',
  /** 登录页 / meta 主副标 */
  tagline: '翻译、写作、知识与多模态创作一站式工作台',
  /** 登录页补充说明 */
  blurb:
    '面向内容生产与知识协作：从实时翻译到长篇写作，从知识库问答到音乐、漫剧与 UI 原型，统一在同一工作台完成。',
  documentTitle: 'PeaceTalk · AI 翻译与写作',
  metaDescription: 'PeaceTalk — AI 翻译与写作工作台：实时翻译、小说创作、知识库问答、音乐与漫剧、UI 原型。'
} as const;

export const APP_CAPABILITIES = [
  {
    key: 'translation',
    title: '翻译助手',
    detail: '语音与文本流式翻译，历史检索、收藏夹与常用语管理'
  },
  {
    key: 'writing',
    title: '写作系统',
    detail: '长中篇大纲与逐章生成，短篇 SKILL、批量生产与番茄发布'
  },
  {
    key: 'knowledge',
    title: '知识库',
    detail: '资料入库解析，检索问答、引用证据与图谱辅助'
  },
  {
    key: 'multimodal',
    title: '音乐 · 漫剧',
    detail: '歌词与音频生成，剧本分镜、渲染预览与 Provider 配置'
  },
  {
    key: 'prototype',
    title: 'UI 原型',
    detail: '从产品想法生成可预览界面与可复用设计 SKILL'
  }
] as const;
