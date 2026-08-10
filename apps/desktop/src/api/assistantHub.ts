import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr';
import { getHubUrl } from './config';

type TokenProvider = () => string | Promise<string>;

let tokenProvider: TokenProvider = () =>
  localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken') ?? '';

export function setAssistantHubAccessTokenProvider(provider: TokenProvider) {
  tokenProvider = provider;
}

async function resolveAccessToken() {
  const token = tokenProvider();
  return token instanceof Promise ? token : token;
}

export function createAssistantHub(): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(getHubUrl('/hubs/assistant'), {
      accessTokenFactory: () => resolveAccessToken()
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();
}
