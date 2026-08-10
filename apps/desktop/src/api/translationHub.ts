import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { getHubUrl } from './config';

function getAccessToken() {
  return localStorage.getItem('accessToken') ?? sessionStorage.getItem('accessToken') ?? '';
}

export function createTranslationHub() {
  return new HubConnectionBuilder()
    .withUrl(getHubUrl('/hubs/translation'), {
      accessTokenFactory: getAccessToken
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Information)
    .build();
}
