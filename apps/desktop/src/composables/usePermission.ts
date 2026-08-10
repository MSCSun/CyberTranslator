import { computed } from 'vue';
import { useAuthStore } from '../stores/auth';

export function usePermission() {
  const auth = useAuthStore();

  const permissions = computed(() => auth.permissions);
  const roles = computed(() => auth.roles);

  function hasPermission(code: string) {
    return auth.permissions.includes(code);
  }

  function hasAnyPermission(codes: string[]) {
    return codes.some(code => auth.permissions.includes(code));
  }

  function hasRole(code: string) {
    return auth.roles.includes(code);
  }

  return {
    permissions,
    roles,
    hasPermission,
    hasAnyPermission,
    hasRole
  };
}
