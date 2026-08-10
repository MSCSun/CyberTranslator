import { HubConnectionBuilder, LogLevel, type HubConnection } from '@microsoft/signalr';
import { getHubUrl } from './config';

type TokenProvider = () => string | Promise<string>;

let tokenProvider: TokenProvider = () =>
  localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken') ?? '';

export function setKnowledgeHubAccessTokenProvider(provider: TokenProvider) {
  tokenProvider = provider;
}

async function resolveAccessToken() {
  const token = tokenProvider();
  return token instanceof Promise ? token : token;
}

export function createKnowledgeHub(): HubConnection {
  return new HubConnectionBuilder()
    .withUrl(getHubUrl('/hubs/knowledge'), {
      accessTokenFactory: () => resolveAccessToken()
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Warning)
    .build();
}
