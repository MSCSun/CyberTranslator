import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { getHubUrl } from './config';

type TokenProvider = () => string | Promise<string>;

let tokenProvider: TokenProvider = () =>
  localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken') ?? '';

export function setDramaHubAccessTokenProvider(provider: TokenProvider) {
  tokenProvider = provider;
}

async function resolveAccessToken() {
  const token = tokenProvider();
  return token instanceof Promise ? token : token;
}

export function createDramaHub() {
  return new HubConnectionBuilder()
    .withUrl(getHubUrl('/hubs/drama'), {
      accessTokenFactory: () => resolveAccessToken()
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Information)
    .build();
}

let sharedHub: ReturnType<typeof createDramaHub> | null = null;

export async function getSharedDramaHub() {
  if (!sharedHub) {
    sharedHub = createDramaHub();
  }
  if (sharedHub.state === 'Disconnected') {
    await sharedHub.start();
  }
  return sharedHub;
}

export async function stopSharedDramaHub() {
  if (sharedHub && sharedHub.state !== 'Disconnected') {
    await sharedHub.stop();
  }
  sharedHub = null;
}

export interface StreamScriptRequest {
  sourceChapterId?: string;
  extraHint?: string;
}
