import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { getHubUrl } from './config';

type TokenProvider = () => string | Promise<string>;

let tokenProvider: TokenProvider = () =>
  localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken') ?? '';

export function setPrototypeHubAccessTokenProvider(provider: TokenProvider) {
  tokenProvider = provider;
}

async function resolveAccessToken() {
  const token = tokenProvider();
  return token instanceof Promise ? token : token;
}

export function createPrototypeHub() {
  return new HubConnectionBuilder()
    .withUrl(getHubUrl('/hubs/prototype'), {
      accessTokenFactory: () => resolveAccessToken()
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Information)
    .build();
}

let sharedHub: ReturnType<typeof createPrototypeHub> | null = null;

export async function getSharedPrototypeHub() {
  if (!sharedHub) {
    sharedHub = createPrototypeHub();
  }
  if (sharedHub.state === 'Disconnected') {
    await sharedHub.start();
  }
  return sharedHub;
}

export async function stopSharedPrototypeHub() {
  if (sharedHub && sharedHub.state !== 'Disconnected') {
    await sharedHub.stop();
  }
  sharedHub = null;
}
