import { api } from './http';

export interface OperationLogItem {
  id: string;
  userId?: string;
  userDisplay: string;
  userEmail?: string;
  operationContent: string;
  result: string;
  resultDetail?: string;
  module?: string;
  httpMethod?: string;
  requestPath?: string;
  ipAddress?: string;
  createdAt: string;
}

export interface PagedOperationLogsResponse {
  items: OperationLogItem[];
  page: number;
  pageSize: number;
  total: number;
}

export async function listOperationLogs(params: {
  page?: number;
  pageSize?: number;
  keyword?: string;
  module?: string;
  result?: '' | '成功' | '失败' | 'success' | 'failure';
}): Promise<PagedOperationLogsResponse> {
  const { data } = await api.get<PagedOperationLogsResponse>('/api/system/operation-logs', {
    params: {
      page: params.page ?? 1,
      pageSize: params.pageSize ?? 20,
      keyword: params.keyword || undefined,
      module: params.module || undefined,
      result: params.result || undefined
    }
  });
  return data;
}

export const OperationLogModuleLabels: Record<string, string> = {
  system: '系统管理',
  auth: '认证',
  writing: '写作',
  translation: '翻译',
  other: '其他'
};
