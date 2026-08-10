import type { Component } from 'vue';
import {
  Clock,
  Collection,
  Cpu,
  EditPen,
  Headset,
  VideoCamera,
  HomeFilled,
  Key,
  List,
  Microphone,
  Reading,
  Star,
  Tools,
  Document,
  Monitor,
  User,
  Memo,
  CollectionTag,
  FolderOpened
} from '@element-plus/icons-vue';
import { PermissionCodes } from '../api/rbac';

export type AppModuleKey =
  | 'home'
  | 'translate'
  | 'history'
  | 'favorites'
  | 'phrases'
  | 'novel-books'
  | 'novel'
  | 'short-story'
  | 'short-story-skills'
  | 'short-story-batch'
  | 'writing-settings'
  | 'music-projects'
  | 'music-studio'
  | 'music-skills'
  | 'music-providers'
  | 'drama-projects'
  | 'drama-studio'
  | 'drama-skills'
  | 'drama-providers'
  | 'knowledge'
  | 'knowledge-assets'
  | 'ui-prototype'
  | 'prototype-skills'
  | 'system-users'
  | 'system-roles'
  | 'system-permissions'
  | 'system-login-sessions'
  | 'system-operation-logs'
  | 'system-ai-models'
  | 'external-agent'
  | 'external-agent-settings';

export interface NavItemDef {
  key: AppModuleKey;
  label: string;
  icon: Component;
  permission: string;
  group: 'home' | 'translation' | 'writing' | 'music' | 'drama' | 'knowledge' | 'prototype' | 'system';
  description?: string;
}

export const NAV_ITEMS: NavItemDef[] = [
  {
    key: 'home',
    label: '首页',
    icon: HomeFilled,
    permission: PermissionCodes.menuHome,
    group: 'home',
    description: '工作台概览与快捷入口'
  },
  {
    key: 'translate',
    label: '实时翻译',
    icon: Microphone,
    permission: PermissionCodes.menuTranslationTranslate,
    group: 'translation',
    description: '语音与文本流式翻译'
  },
  {
    key: 'history',
    label: '翻译历史',
    icon: Clock,
    permission: PermissionCodes.menuTranslationHistory,
    group: 'translation',
    description: '检索与复用历史译文'
  },
  {
    key: 'favorites',
    label: '收藏夹',
    icon: Star,
    permission: PermissionCodes.menuTranslationFavorites,
    group: 'translation',
    description: '精选译文快速调用'
  },
  {
    key: 'phrases',
    label: '常用语',
    icon: Collection,
    permission: PermissionCodes.menuTranslationPhrases,
    group: 'translation',
    description: '短语库与标签管理'
  },
  {
    key: 'novel-books',
    label: '书本管理',
    icon: Reading,
    permission: PermissionCodes.menuWritingBooks,
    group: 'writing',
    description: '书本列表、详情与番茄发布'
  },
  {
    key: 'novel',
    label: '长中篇创作',
    icon: EditPen,
    permission: PermissionCodes.menuWritingNovel,
    group: 'writing',
    description: '长篇与中篇大纲、角色与逐章生成'
  },
  {
    key: 'short-story',
    label: '短篇创作',
    icon: Memo,
    permission: PermissionCodes.menuWritingShortStory,
    group: 'writing',
    description: '标题概要标签 + SKILL 一键生成短篇'
  },
  {
    key: 'short-story-skills',
    label: '短篇 SKILL',
    icon: Collection,
    permission: PermissionCodes.menuWritingShortStorySkills,
    group: 'writing',
    description: '短篇 SKILL 模板库管理'
  },
  {
    key: 'short-story-batch',
    label: '短篇批量生产',
    icon: List,
    permission: PermissionCodes.menuWritingShortStoryBatch,
    group: 'writing',
    description: '批量创建与无人值守生成短篇'
  },
  {
    key: 'writing-settings',
    label: '写作配置',
    icon: Tools,
    permission: PermissionCodes.menuWritingSettings,
    group: 'writing',
    description: '参考库解析与番茄凭证'
  },
  {
    key: 'music-projects',
    label: '音乐项目',
    icon: Headset,
    permission: PermissionCodes.menuMusicProjects,
    group: 'music',
    description: '音乐项目列表与管理'
  },
  {
    key: 'music-studio',
    label: '创作工作台',
    icon: EditPen,
    permission: PermissionCodes.menuMusicStudio,
    group: 'music',
    description: '歌词辅助、生成与导出'
  },
  {
    key: 'music-skills',
    label: '音乐 SKILL',
    icon: Memo,
    permission: PermissionCodes.menuMusicSkills,
    group: 'music',
    description: '音乐创作风格与 Suno 参数模板'
  },
  {
    key: 'music-providers',
    label: '音乐 Provider',
    icon: Cpu,
    permission: PermissionCodes.menuMusicProviders,
    group: 'music',
    description: '音频 AI Provider 配置'
  },
  {
    key: 'drama-projects',
    label: '漫剧项目',
    icon: VideoCamera,
    permission: PermissionCodes.menuDramaProjects,
    group: 'drama',
    description: '漫剧项目列表与管理'
  },
  {
    key: 'drama-studio',
    label: '创作工作台',
    icon: EditPen,
    permission: PermissionCodes.menuDramaStudio,
    group: 'drama',
    description: '剧本分镜编辑、渲染与预览'
  },
  {
    key: 'drama-skills',
    label: '漫剧 SKILL',
    icon: Memo,
    permission: PermissionCodes.menuDramaSkills,
    group: 'drama',
    description: '漫剧视觉风格与分镜规范模板'
  },
  {
    key: 'drama-providers',
    label: '漫剧 Provider',
    icon: Cpu,
    permission: PermissionCodes.menuDramaProviders,
    group: 'drama',
    description: '视频 AI Provider 配置'
  },
  {
    key: 'knowledge-assets',
    label: '知识资料',
    icon: FolderOpened,
    permission: PermissionCodes.menuKnowledgeAssets,
    group: 'knowledge',
    description: '资料上传、解析预览与父子块溯源'
  },
  {
    key: 'knowledge',
    label: '知识库问答',
    icon: CollectionTag,
    permission: PermissionCodes.menuKnowledge,
    group: 'knowledge',
    description: '检索问答、引用证据与向量库调试'
  },
  {
    key: 'ui-prototype',
    label: 'UI 原型',
    icon: Monitor,
    permission: PermissionCodes.menuPrototypeStudio,
    group: 'prototype',
    description: '想法生成 HTML/CSS 界面原型'
  },
  {
    key: 'prototype-skills',
    label: 'UI SKILL',
    icon: Memo,
    permission: PermissionCodes.menuPrototypeSkills,
    group: 'prototype',
    description: 'UI 视觉规范与输出约束模板'
  },
  {
    key: 'system-users',
    label: '用户管理',
    icon: User,
    permission: PermissionCodes.menuSystemUsers,
    group: 'system',
    description: '用户账户与角色分配'
  },
  {
    key: 'system-roles',
    label: '角色管理',
    icon: Key,
    permission: PermissionCodes.menuSystemRoles,
    group: 'system',
    description: '角色与菜单权限配置'
  },
  {
    key: 'system-permissions',
    label: '权限清单',
    icon: List,
    permission: PermissionCodes.menuSystemPermissions,
    group: 'system',
    description: '系统权限目录'
  },
  {
    key: 'system-login-sessions',
    label: '登录管理',
    icon: Monitor,
    permission: PermissionCodes.menuSystemSessions,
    group: 'system',
    description: '登录 IP、来源、地址与在线状态'
  },
  {
    key: 'system-operation-logs',
    label: '操作日志',
    icon: Document,
    permission: PermissionCodes.menuSystemOperationLogs,
    group: 'system',
    description: '用户操作审计与结果记录'
  },
  {
    key: 'system-ai-models',
    label: 'AI 模型配置',
    icon: Cpu,
    permission: PermissionCodes.menuSystemModels,
    group: 'system',
    description: '模型供应商与用途配置'
  },
  {
    key: 'external-agent',
    label: '外部 Agent',
    icon: Tools,
    permission: PermissionCodes.menuExternalAgent,
    group: 'system',
    description: 'Cursor 桥接任务与结果'
  },
  {
    key: 'external-agent-settings',
    label: '外部 Agent 设置',
    icon: Key,
    permission: PermissionCodes.menuExternalAgentSettings,
    group: 'system',
    description: 'Python / Cursor / 续杯路径配置'
  }
];

/** 登录后默认 landing 优先级 */
export const DEFAULT_MODULE_PRIORITY: AppModuleKey[] = [
  'home',
  'translate',
  'novel-books',
  'novel',
  'short-story',
  'short-story-skills',
  'history',
  'favorites',
  'phrases',
  'writing-settings',
  'music-projects',
  'music-studio',
  'music-providers',
  'drama-projects',
  'drama-studio',
  'drama-providers',
  'knowledge-assets',
  'knowledge',
  'ui-prototype',
  'prototype-skills',
  'system-users',
  'system-login-sessions',
  'system-operation-logs',
  'system-ai-models',
  'external-agent',
  'external-agent-settings',
  'system-roles',
  'system-permissions'
];

export const MODULE_PERMISSION_MAP = Object.fromEntries(
  NAV_ITEMS.map(item => [item.key, item.permission])
) as Record<AppModuleKey, string>;

export function filterNavItems(
  permissions: readonly string[],
  group?: NavItemDef['group']
): NavItemDef[] {
  const permSet = new Set(permissions);
  return NAV_ITEMS.filter(item => {
    if (group && item.group !== group) return false;
    return permSet.has(item.permission);
  });
}

export function resolveDefaultModule(permissions: readonly string[]): AppModuleKey | null {
  const permSet = new Set(permissions);
  for (const key of DEFAULT_MODULE_PRIORITY) {
    const perm = MODULE_PERMISSION_MAP[key];
    if (permSet.has(perm)) return key;
  }
  return null;
}

export function canAccessModule(module: AppModuleKey, permissions: readonly string[]): boolean {
  const perm = MODULE_PERMISSION_MAP[module];
  return permissions.includes(perm);
}
