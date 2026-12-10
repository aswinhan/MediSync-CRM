import { createContext, useContext, type ReactNode } from 'react';

export interface DocumentUploadScopeValue {
  ownerEntityType: 'Practitioner' | 'Organization';
  ownerEntityId: string | null;
}

const DocumentUploadScopeContext = createContext<DocumentUploadScopeValue | null>(null);

export function DocumentUploadScopeProvider({
  value,
  children,
}: {
  value: DocumentUploadScopeValue;
  children: ReactNode;
}) {
  return (
    <DocumentUploadScopeContext.Provider value={value}>
      {children}
    </DocumentUploadScopeContext.Provider>
  );
}

export function useDocumentUploadScope(): DocumentUploadScopeValue | null {
  return useContext(DocumentUploadScopeContext);
}
