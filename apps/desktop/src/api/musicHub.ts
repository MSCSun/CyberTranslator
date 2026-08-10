import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { getHubUrl } from './config';

type TokenProvider = () => string | Promise<string>;

let tokenProvider: TokenProvider = () =>
  localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken') ?? '';

export function setMusicHubAccessTokenProvider(provider: TokenProvider) {
  tokenProvider = provider;
}

async function resolveAccessToken() {
  const token = tokenProvider();
  return token instanceof Promise ? token : token;
}

export function createMusicHub() {
  return new HubConnectionBuilder()
    .withUrl(getHubUrl('/hubs/music'), {
      accessTokenFactory: () => resolveAccessToken()
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Information)
    .build();
}

let sharedHub: ReturnType<typeof createMusicHub> | null = null;

export async function getSharedMusicHub() {
  if (!sharedHub) {
    sharedHub = createMusicHub();
  }
  if (sharedHub.state === 'Disconnected') {
    await sharedHub.start();
  }
  return sharedHub;
}

export async function stopSharedMusicHub() {
  if (sharedHub && sharedHub.state !== 'Disconnected') {
    await sharedHub.stop();
  }
  sharedHub = null;
}

export interface GenerateLyricsRequest {
  theme?: string;
  mood?: string;
  genre?: string;
  language?: string;
  targetDurationSeconds?: number;
}
