import { useMemo, useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { extractApiErrorMessage } from '../../services/apiClient';
import {
  moduleApi,
  type MasterPicklistItemDto,
  type UpsertMasterPicklistItemRequest,
} from '../../services/moduleApi';
import { MASTER_DATA_QUERY_KEY } from '../../hooks/useMasterData';

const EMPTY_FORM: UpsertMasterPicklistItemRequest = {
  category: '',
  code: '',
  label: '',
  subCategoryOrOrg: null,
  sortOrder: 0,
};

export function MasterDataPage() {
  const queryClient = useQueryClient();
  const [form, setForm] = useState(EMPTY_FORM);
  const [editingItem, setEditingItem] = useState<MasterPicklistItemDto | null>(null);
  const [errorMessage, setErrorMessage] = useState('');
  const [successMessage, setSuccessMessage] = useState('');
  const dataQuery = useQuery({
    queryKey: [...MASTER_DATA_QUERY_KEY, 'admin'],
    queryFn: async () => (await moduleApi.getAllMasterData()).data,
  });

  const invalidateMasterData = async () => {
    await queryClient.invalidateQueries({ queryKey: MASTER_DATA_QUERY_KEY });
    await queryClient.invalidateQueries({ queryKey: [...MASTER_DATA_QUERY_KEY, 'admin'] });
  };

  const saveMutation = useMutation({
    mutationFn: async (request: UpsertMasterPicklistItemRequest) => editingItem
      ? moduleApi.updateMasterPicklistItem(editingItem.id, request)
      : moduleApi.createMasterPicklistItem(request),
    onSuccess: async () => {
      await invalidateMasterData();
      setEditingItem(null);
      setForm(EMPTY_FORM);
      setErrorMessage('');
      setSuccessMessage('Master data saved.');
    },
    onError: (error: unknown) => setErrorMessage(extractApiErrorMessage(error, 'Could not save master data.')),
  });

  const toggleMutation = useMutation({
    mutationFn: (id: string) => moduleApi.toggleMasterPicklistItem(id),
    onSuccess: async () => {
      await invalidateMasterData();
      setErrorMessage('');
    },
    onError: (error: unknown) => setErrorMessage(extractApiErrorMessage(error, 'Could not update the master-data item.')),
  });

  const categories = useMemo(
    () => [...new Set((dataQuery.data ?? []).map((group) => group.category))].sort(),
    [dataQuery.data],
  );
  const items = (dataQuery.data ?? []).flatMap((group) => group.items);

  function submitForm(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSuccessMessage('');
    saveMutation.mutate(form);
  }

  function beginEdit(item: MasterPicklistItemDto) {
    setEditingItem(item);
    setForm({
      category: item.category,
      code: item.code,
      label: item.label,
      subCategoryOrOrg: item.subCategoryOrOrg,
      sortOrder: item.sortOrder,
    });
    setErrorMessage('');
    setSuccessMessage('');
  }

  function cancelEdit() {
    setEditingItem(null);
    setForm(EMPTY_FORM);
    setErrorMessage('');
  }

  return (
    <div className="flex max-w-290 flex-col gap-lg">
      <header className="flex flex-col gap-xs">
        <h1 className="font-headline text-headline-display text-on-surface">Master Data</h1>
        <p className="font-body text-body-md text-on-surface-muted">
          Manage the active credentialing picklist values used throughout the application.
        </p>
      </header>

      {errorMessage && <p role="alert" className="rounded-md border border-error/30 bg-error-subtle px-md py-sm text-body-sm text-on-error-subtle">{errorMessage}</p>}
      {successMessage && <p role="status" className="rounded-md border border-success/30 bg-success-subtle px-md py-sm text-body-sm text-on-surface">{successMessage}</p>}
      {dataQuery.isLoading && <p role="status" className="text-body-sm text-on-surface-muted">Loading master data…</p>}
      {dataQuery.isError && <p role="alert" className="text-body-sm text-error">{extractApiErrorMessage(dataQuery.error, 'Could not load master data.')}</p>}

      <section className="rounded-lg border border-border-subtle bg-surface p-lg">
        <h2 className="mb-md font-headline text-headline-md text-on-surface">{editingItem ? 'Edit picklist item' : 'Add picklist item'}</h2>
        <form className="grid grid-cols-1 gap-md md:grid-cols-2" onSubmit={submitForm}>
          <label className="flex flex-col gap-xs font-label text-label-md text-on-surface">
            Category
            <input required list="master-data-categories" value={form.category} onChange={(event) => setForm((current) => ({ ...current, category: event.target.value }))} className="h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-sm" />
            <datalist id="master-data-categories">{categories.map((category) => <option key={category} value={category} />)}</datalist>
          </label>
          <label className="flex flex-col gap-xs font-label text-label-md text-on-surface">
            Code
            <input required value={form.code} onChange={(event) => setForm((current) => ({ ...current, code: event.target.value }))} className="h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-sm" />
          </label>
          <label className="flex flex-col gap-xs font-label text-label-md text-on-surface">
            Label
            <input required value={form.label} onChange={(event) => setForm((current) => ({ ...current, label: event.target.value }))} className="h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-sm" />
          </label>
          <label className="flex flex-col gap-xs font-label text-label-md text-on-surface">
            Subcategory / organization
            <input value={form.subCategoryOrOrg ?? ''} onChange={(event) => setForm((current) => ({ ...current, subCategoryOrOrg: event.target.value || null }))} className="h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-sm" />
          </label>
          <label className="flex flex-col gap-xs font-label text-label-md text-on-surface">
            Sort order
            <input type="number" value={form.sortOrder} onChange={(event) => setForm((current) => ({ ...current, sortOrder: Number(event.target.value) }))} className="h-9.5 rounded-md border border-border bg-surface-input px-3 text-body-sm" />
          </label>
          <div className="flex items-end gap-sm">
            <button type="submit" disabled={saveMutation.isPending} className="rounded-md bg-primary px-md py-sm font-label text-label-md text-on-primary disabled:opacity-60">{saveMutation.isPending ? 'Saving…' : 'Save item'}</button>
            {editingItem && <button type="button" onClick={cancelEdit} className="rounded-md border border-border px-md py-sm font-label text-label-md text-on-surface">Cancel</button>}
          </div>
        </form>
      </section>

      <section className="overflow-hidden rounded-lg border border-border-subtle bg-surface">
        <div className="border-b border-border-subtle px-lg py-md">
          <h2 className="font-headline text-headline-md text-on-surface">Picklist options ({items.length})</h2>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-body-sm">
            <thead className="bg-surface-input text-label-md text-on-surface-muted"><tr><th className="px-md py-sm">Category</th><th className="px-md py-sm">Code</th><th className="px-md py-sm">Label</th><th className="px-md py-sm">Subcategory / organization</th><th className="px-md py-sm">Order</th><th className="px-md py-sm">Status</th><th className="px-md py-sm">Actions</th></tr></thead>
            <tbody>{items.map((item) => (
              <tr key={item.id} className="border-t border-border-subtle">
                <td className="px-md py-sm">{item.category}</td><td className="px-md py-sm">{item.code}</td><td className="px-md py-sm">{item.label}</td><td className="px-md py-sm">{item.subCategoryOrOrg ?? '—'}</td><td className="px-md py-sm">{item.sortOrder}</td><td className="px-md py-sm">{item.isActive ? 'Active' : 'Inactive'}</td>
                <td className="px-md py-sm"><div className="flex gap-sm"><button type="button" onClick={() => beginEdit(item)} className="font-label text-label-md text-primary">Edit</button><button type="button" disabled={toggleMutation.isPending} onClick={() => toggleMutation.mutate(item.id)} className="font-label text-label-md text-primary">{item.isActive ? 'Deactivate' : 'Activate'}</button></div></td>
              </tr>
            ))}</tbody>
          </table>
          {!dataQuery.isLoading && items.length === 0 && <p className="p-lg text-body-sm text-on-surface-muted">No master-data options are available.</p>}
        </div>
      </section>
    </div>
  );
}
