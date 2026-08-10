import { computed, onBeforeUnmount, ref, watch, type Ref } from 'vue';
import { dramaAssetPath } from '../api/drama';
import { api } from '../api/http';

/** 稳定加载漫剧资产缩略图，避免双向绑定导致反复 revoke blob。 */
export function useDramaAssetThumbs(
  projectId: Ref<string | undefined>,
  episodeId: Ref<string | undefined>,
  paths: Ref<string[]>
) {
  const urls = ref<Record<string, string>>({});
  const blobUrls: string[] = [];
  let loadToken = 0;

  const pathKey = computed(() =>
    [...new Set(paths.value.filter(Boolean))].sort().join('\0')
  );

  async function reload() {
    const token = ++loadToken;
    const pid = projectId.value;
    const eid = episodeId.value;
    const list = pathKey.value ? pathKey.value.split('\0') : [];

    if (!pid || !eid || list.length === 0) {
      for (const url of blobUrls) URL.revokeObjectURL(url);
      blobUrls.length = 0;
      urls.value = {};
      return;
    }

    // 复用已有 blob，只拉新增路径
    const next: Record<string, string> = {};
    const created: string[] = [];
    const keep = new Set(list);

    for (const path of list) {
      if (urls.value[path]) {
        next[path] = urls.value[path];
        continue;
      }
      if (token !== loadToken) return;
      try {
        const { data } = await api.get<Blob>(dramaAssetPath(pid, eid, path), {
          responseType: 'blob'
        });
        if (token !== loadToken) return;
        if (!(data instanceof Blob) || data.size === 0 || data.type.includes('json')) {
          continue;
        }
        const url = URL.createObjectURL(data);
        created.push(url);
        next[path] = url;
      } catch {
        /* missing asset */
      }
    }

    if (token !== loadToken) {
      for (const url of created) URL.revokeObjectURL(url);
      return;
    }

    for (const [path, url] of Object.entries(urls.value)) {
      if (!keep.has(path) && !next[path]) {
        URL.revokeObjectURL(url);
      }
    }
    blobUrls.length = 0;
    blobUrls.push(...Object.values(next));
    urls.value = next;
  }

  watch(
    [projectId, episodeId, pathKey],
    () => {
      void reload();
    },
    { immediate: true }
  );

  onBeforeUnmount(() => {
    loadToken++;
    for (const url of blobUrls) URL.revokeObjectURL(url);
    blobUrls.length = 0;
  });

  function urlOf(relativePath?: string | null) {
    if (!relativePath) return '';
    return urls.value[relativePath] || '';
  }

  return { urls, urlOf, reload };
}
