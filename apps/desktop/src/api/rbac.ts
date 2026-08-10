import { api } from './http';

export interface RoleItem {
  id: string;
  code: string;
  name: string;
  description?: string;
  isSystem: boolean;
  permissionCodes: string[];
  createdAt: string;
}

export interface PermissionItem {
  id: string;
  code: string;
  name: string;
  module: string;
  description?: string;
}

export interface UserAccessProfile {
  userId: string;
  roles: string[];
  permissions: string[];
}

export async function getMyAccess(): Promise<UserAccessProfile> {
  const { data } = await api.get<UserAccessProfile>('/api/system/rbac/me');
  return data;
}

export async function listRoles(): Promise<RoleItem[]> {
  const { data } = await api.get<RoleItem[]>('/api/system/roles');
  return data;
}

export async function listPermissions(): Promise<PermissionItem[]> {
  const { data } = await api.get<PermissionItem[]>('/api/system/permissions');
  return data;
}

export async function createRole(payload: {
  code: string;
  name: string;
  description?: string;
}): Promise<RoleItem> {
  const { data } = await api.post<RoleItem>('/api/system/roles', payload);
  return data;
}

export async function updateRole(id: string, payload: { name: string; description?: string }): Promise<RoleItem> {
  const { data } = await api.put<RoleItem>(`/api/system/roles/${id}`, payload);
  return data;
}

export async function deleteRole(id: string): Promise<void> {
  await api.delete(`/api/system/roles/${id}`);
}

export async function setRolePermissions(id: string, permissionCodes: string[]): Promise<RoleItem> {
  const { data } = await api.put<RoleItem>(`/api/system/roles/${id}/permissions`, { permissionCodes });
  return data;
}

export async function setUserRoles(userId: string, roleCodes: string[]): Promise<void> {
  await api.put(`/api/system/users/${userId}/roles`, { roleCodes });
}

export interface GuestAccessDto {
  enabled: boolean;
}

export async function getPublicGuestAccess(): Promise<GuestAccessDto> {
  const { data } = await api.get<GuestAccessDto>('/api/auth/guest-access');
  return data;
}

export async function getGuestAccess(): Promise<GuestAccessDto> {
  const { data } = await api.get<GuestAccessDto>('/api/system/guest-access');
  return data;
}

export async function updateGuestAccess(enabled: boolean): Promise<GuestAccessDto> {
  const { data } = await api.put<GuestAccessDto>('/api/system/guest-access', { enabled });
  return data;
}

export const RoleCodes = {
  superAdmin: 'SuperAdmin',
  admin: 'Admin',
  user: 'User',
  guest: 'Guest'
} as const;

export const PermissionCodes = {
  usersReadAll: 'users.read.all',
  usersReadSelf: 'users.read.self',
  usersWriteAll: 'users.write.all',
  usersPasswordReset: 'users.password.reset',
  rolesRead: 'roles.read',
  rolesWrite: 'roles.write',
  permissionsRead: 'permissions.read',
  rbacAssign: 'rbac.assign',
  translationUse: 'translation.use',
  phrasesRead: 'phrases.read',
  phrasesWrite: 'phrases.write',
  novelUse: 'novel.use',
  writingSettingsRead: 'writing.settings.read',
  writingSettingsWrite: 'writing.settings.write',
  menuHome: 'menu.home',
  menuTranslationTranslate: 'menu.translation.translate',
  menuTranslationHistory: 'menu.translation.history',
  menuTranslationFavorites: 'menu.translation.favorites',
  menuTranslationPhrases: 'menu.translation.phrases',
  menuWritingBooks: 'menu.writing.books',
  menuWritingNovel: 'menu.writing.novel',
  menuWritingShortStory: 'menu.writing.short_story',
  menuWritingShortStorySkills: 'menu.writing.short_story_skills',
  menuWritingShortStoryBatch: 'menu.writing.short_story_batch',
  shortStorySkillsManage: 'short_story_skills.manage',
  shortStoryBatchManage: 'short_story_batch.manage',
  menuWritingSettings: 'menu.writing.settings',
  menuMusicProjects: 'menu.music.projects',
  menuMusicStudio: 'menu.music.studio',
  menuMusicSkills: 'menu.music.skills',
  musicSkillsManage: 'music.skills.manage',
  menuMusicProviders: 'menu.music.providers',
  musicUse: 'music.use',
  musicProvidersRead: 'music.providers.read',
  musicProvidersWrite: 'music.providers.write',
  menuDramaProjects: 'menu.drama.projects',
  menuDramaStudio: 'menu.drama.studio',
  menuDramaSkills: 'menu.drama.skills',
  menuDramaProviders: 'menu.drama.providers',
  dramaUse: 'drama.use',
  dramaSkillsManage: 'drama.skills.manage',
  dramaProvidersRead: 'drama.providers.read',
  dramaProvidersWrite: 'drama.providers.write',
  prototypeUse: 'prototype.use',
  prototypeSkillsManage: 'prototype.skills.manage',
  menuPrototypeStudio: 'menu.prototype.studio',
  menuPrototypeSkills: 'menu.prototype.skills',
  menuSystemUsers: 'menu.system.users',
  menuSystemRoles: 'menu.system.roles',
  menuSystemPermissions: 'menu.system.permissions',
  menuSystemSessions: 'menu.system.sessions',
  menuSystemOperationLogs: 'menu.system.operation_logs',
  menuSystemModels: 'menu.system.models',
  operationLogsReadAll: 'operation_logs.read.all',
  sessionsReadAll: 'sessions.read.all',
  sessionsRevoke: 'sessions.revoke',
  modelsRead: 'models.read',
  modelsWrite: 'models.write',
  externalAgentRun: 'external.agent.run',
  externalAgentManage: 'external.agent.manage',
  menuExternalAgent: 'menu.external.agent',
  menuExternalAgentSettings: 'menu.external.agent.settings',
  knowledgeUse: 'knowledge.use',
  menuKnowledge: 'menu.knowledge',
  menuKnowledgeAssets: 'menu.knowledge.assets'
} as const;
