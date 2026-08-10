import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { getHubUrl } from './config';

export interface ContentChunkEvent {
  chapterId: string;
  jobId?: string;
  text: string;
  done: boolean;
}

export interface AiStreamChunkEvent {
  jobId: string;
  operation: string;
  text: string;
  done: boolean;
}

export interface SensitiveCheckProgressEvent {
  sessionId: string;
  currentIndex?: number;
  totalChapters?: number;
  chapterNumber?: number;
  chapterTitle?: string;
  phase: string;
}

export interface JobStartedEvent {
  jobId: string;
  jobType: string;
  novelId: string;
  chapterId?: string;
  status: number;
  streamText?: string;
}

export interface JobControlEvent {
  jobId: string;
  status: number;
  message: string;
}

type TokenProvider = () => string | Promise<string>;

let tokenProvider: TokenProvider = () =>
  localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken') ?? '';

export function setHubAccessTokenProvider(provider: TokenProvider) {
  tokenProvider = provider;
}

async function resolveAccessToken() {
  const token = tokenProvider();
  return token instanceof Promise ? token : token;
}

export function createNovelHub() {
  return new HubConnectionBuilder()
    .withUrl(getHubUrl('/hubs/novel'), {
      accessTokenFactory: () => resolveAccessToken()
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Information)
    .build();
}

/** 持久化 Hub 连接，供任务暂停/续跑使用 */
let sharedHub: ReturnType<typeof createNovelHub> | null = null;

export async function getSharedNovelHub() {
  if (!sharedHub) {
    sharedHub = createNovelHub();
  }
  if (sharedHub.state === 'Disconnected') {
    await sharedHub.start();
  }
  return sharedHub;
}

export async function stopSharedNovelHub() {
  if (sharedHub && sharedHub.state !== 'Disconnected') {
    await sharedHub.stop();
  }
  sharedHub = null;
}
