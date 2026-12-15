import { useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { moduleApi } from '../services/moduleApi';

export const MASTER_DATA_QUERY_KEY = ['master-data'] as const;

export function useMasterData() {
  const query = useQuery({
    queryKey: MASTER_DATA_QUERY_KEY,
    queryFn: async () => (await moduleApi.getMasterData()).data,
  });

  const optionsByCategory = useMemo(
    () => new Map((query.data ?? []).map((group) => [
      group.category,
      [...group.items]
        .sort((left, right) => left.label.localeCompare(right.label, undefined, { sensitivity: 'base' }))
        .map((item) => ({
          value: item.code,
          label: group.category === 'NursingCertification'
            ? `${item.label} (${item.subCategoryOrOrg ?? 'Organization not listed'})`
            : item.label,
        })),
    ])),
    [query.data],
  );

  const itemsByCategory = useMemo(
    () => new Map((query.data ?? []).map((group) => [group.category, group.items])),
    [query.data],
  );

  return {
    ...query,
    options: (category: string) => optionsByCategory.get(category) ?? [],
    optionsForSubCategory: (category: string, subCategory: string) =>
      (itemsByCategory.get(category) ?? [])
        .filter((item) => item.subCategoryOrOrg?.toLowerCase() === subCategory.toLowerCase())
        .sort((left, right) => left.label.localeCompare(right.label, undefined, { sensitivity: 'base' }))
        .map((item) => ({
          value: item.code,
          label: item.label,
        })),
  };
}
