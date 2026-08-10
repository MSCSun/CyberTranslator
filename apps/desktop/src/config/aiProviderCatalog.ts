/**
 * AI 渠道资料库（手维清单，非爬取文档）。
 * protocol=openai_chat 可选并回填；info_only 仅展示说明，不可用于聊天配置选填。
 */

export type CatalogProtocol = 'openai_chat' | 'info_only';

export interface CatalogModel {
  /** 请求里使用的模型 ID */
  id: string;
  label: string;
  notes?: string;
  /** 建议用途 code，对应 ModelPurpose */
  suggestedPurposes?: string[];
  /** 是否默认开启推理模式 */
  enableThinking?: boolean;
}

export interface CatalogCapabilityNote {
  id: string;
  label: string;
  notes: string;
}

export interface CatalogChannel {
  id: string;
  label: string;
  providerName: string;
  apiBaseUrl: string;
  protocol: CatalogProtocol;
  docsUrl?: string;
  description?: string;
  models: CatalogModel[];
  /** 非 chat 能力说明（灰显，不可选） */
  infoOnlyCapabilities?: CatalogCapabilityNote[];
}

export const AI_PROVIDER_CATALOG: CatalogChannel[] = [
  {
    id: 'hyunapi',
    label: '汇云 API',
    providerName: 'HyunAPI',
    apiBaseUrl: 'https://ai.hyunapi.top/v1',
    protocol: 'openai_chat',
    docsUrl: 'https://hyunapi.apifox.cn/doc-8713534',
    description:
      'AI 聚合中转（OpenAI Chat 兼容）。选模型后自动填入地址与模型名，粘贴汇云令牌即可。项目内说明见 docs/hyunapi.md。',
    models: [
      {
        id: 'gpt-4o',
        label: 'GPT-4o',
        notes: '综合能力强，适合翻译 / 助手',
        suggestedPurposes: ['Translation', 'Assistant']
      },
      {
        id: 'gpt-4o-mini',
        label: 'GPT-4o Mini',
        notes: '更快更省，适合高频短任务',
        suggestedPurposes: ['Translation', 'Assistant']
      },
      {
        id: 'gpt-4.1',
        label: 'GPT-4.1',
        notes: '长上下文与指令遵循较好',
        suggestedPurposes: ['Writing', 'UiPrototype', 'Assistant']
      },
      {
        id: 'deepseek-chat',
        label: 'DeepSeek Chat',
        notes: '性价比高；漫剧推荐：剧本 / 人物表',
        suggestedPurposes: ['Writing', 'DramaScript', 'DramaCharacter', 'Music']
      },
      {
        id: 'deepseek-reasoner',
        label: 'DeepSeek Reasoner',
        notes: '推理模型；漫剧推荐：分镜细化；建议开启推理并加大超时',
        suggestedPurposes: ['Writing', 'UiPrototype', 'DramaStoryboard'],
        enableThinking: true
      },
      {
        id: 'claude-sonnet-4-20250514',
        label: 'Claude Sonnet 4',
        notes: 'chat 兼容；漫剧推荐：剧本 / 分镜（质量优先）',
        suggestedPurposes: ['Writing', 'UiPrototype', 'DramaScript', 'DramaStoryboard']
      },
      {
        id: 'claude-3-5-sonnet-20241022',
        label: 'Claude 3.5 Sonnet',
        notes: 'chat 兼容格式',
        suggestedPurposes: ['Writing', 'Assistant', 'UiPrototype', 'DramaScript']
      },
      {
        id: 'gemini-2.5-pro',
        label: 'Gemini 2.5 Pro',
        notes: 'chat 兼容格式',
        suggestedPurposes: ['Writing', 'Assistant', 'UiPrototype']
      },
      {
        id: 'gemini-2.5-flash',
        label: 'Gemini 2.5 Flash',
        notes: '更快，适合助手与翻译',
        suggestedPurposes: ['Translation', 'Assistant']
      },
      {
        id: 'qwen-max',
        label: 'Qwen Max',
        notes: '中文场景；漫剧可用：人物表 / 剧本',
        suggestedPurposes: ['Writing', 'Translation', 'DramaScript', 'DramaCharacter']
      }
    ],
    infoOnlyCapabilities: [
      {
        id: 'suno',
        label: '文生音乐 Suno',
        notes: '漫剧 BGM 用；异步任务，请在「音乐提供商」配置，不可用于聊天选填。'
      },
      {
        id: 'midjourney',
        label: '绘画 Midjourney / FLUX / Ideogram',
        notes: '漫剧情绪版/分镜静帧：在「漫剧 Provider」选 HyunAPI（Image），走 /v1/images/generations；不可在本页当 Chat 模型选填。'
      },
      {
        id: 'video',
        label: '视频 veo / sora / 可灵等',
        notes: '漫剧动态：在「漫剧 Provider」选 HyunAPI（Video），默认 /v1/image_to_video；不可在本页当 Chat 模型选填。'
      },
      {
        id: 'whisper-tts',
        label: '音频 Whisper / TTS',
        notes: '漫剧配音可后续用 /v1/audio/speech；当前成片 TTS 为内置链路，不在本页选填。'
      }
    ]
  },
  {
    id: 'deepseek',
    label: 'DeepSeek 官方',
    providerName: 'DeepSeek',
    apiBaseUrl: 'https://api.deepseek.com',
    protocol: 'openai_chat',
    docsUrl: 'https://api-docs.deepseek.com/',
    description: 'DeepSeek 官方 OpenAI 兼容接口。',
    models: [
      {
        id: 'deepseek-chat',
        label: 'deepseek-chat',
        suggestedPurposes: ['Writing', 'Translation', 'Music', 'DramaScript']
      },
      {
        id: 'deepseek-reasoner',
        label: 'deepseek-reasoner',
        notes: '建议开启推理模式',
        suggestedPurposes: ['Writing', 'UiPrototype'],
        enableThinking: true
      }
    ]
  },
  {
    id: 'openai',
    label: 'OpenAI 官方',
    providerName: 'OpenAI',
    apiBaseUrl: 'https://api.openai.com/v1',
    protocol: 'openai_chat',
    docsUrl: 'https://platform.openai.com/docs',
    description: 'OpenAI 官方接口（需可用网络环境）。',
    models: [
      {
        id: 'gpt-4o',
        label: 'gpt-4o',
        suggestedPurposes: ['Translation', 'Assistant']
      },
      {
        id: 'gpt-4o-mini',
        label: 'gpt-4o-mini',
        suggestedPurposes: ['Translation', 'Assistant']
      },
      {
        id: 'gpt-4.1',
        label: 'gpt-4.1',
        suggestedPurposes: ['Writing', 'UiPrototype']
      }
    ]
  }
];

/** 可供选填的渠道（仅 openai_chat） */
export function listSelectableChannels(): CatalogChannel[] {
  return AI_PROVIDER_CATALOG.filter(c => c.protocol === 'openai_chat');
}

export function findChannel(channelId: string | null | undefined): CatalogChannel | undefined {
  if (!channelId) return undefined;
  return AI_PROVIDER_CATALOG.find(c => c.id === channelId);
}

export function findModel(
  channelId: string | null | undefined,
  modelId: string | null | undefined
): CatalogModel | undefined {
  if (!modelId) return undefined;
  return findChannel(channelId)?.models.find(m => m.id === modelId);
}

/** 根据已保存的 BaseUrl / 供应商名尝试匹配资料库渠道 */
export function matchChannelByConfig(
  apiBaseUrl?: string,
  providerName?: string
): CatalogChannel | undefined {
  const url = (apiBaseUrl || '').trim().replace(/\/+$/, '').toLowerCase();
  const name = (providerName || '').trim().toLowerCase();
  if (url) {
    const byUrl = AI_PROVIDER_CATALOG.find(c => {
      const base = c.apiBaseUrl.replace(/\/+$/, '').toLowerCase();
      return url === base || url.startsWith(base) || base.startsWith(url);
    });
    if (byUrl) return byUrl;
  }
  if (name) {
    return AI_PROVIDER_CATALOG.find(
      c => c.providerName.toLowerCase() === name || c.label.toLowerCase() === name || c.id === name
    );
  }
  return undefined;
}
