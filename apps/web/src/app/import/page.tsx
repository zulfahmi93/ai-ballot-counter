'use client';

import { Suspense } from 'react';
import { useSearchParams } from 'next/navigation';
import { ImportFlow } from './import-flow';

function ImportLoading() {
  return (
    <main>
      <p>Loading…</p>
    </main>
  );
}

function ImportPageContent() {
  const searchParams = useSearchParams();
  const electionId = searchParams.get('election_id');

  if (!electionId) {
    return (
      <main>
        <p>No election selected. Please return to the elections list.</p>
      </main>
    );
  }

  return (
    <main>
      <h1>Import categories</h1>
      <ImportFlow electionId={electionId} />
    </main>
  );
}

export default function ImportPage() {
  return (
    <Suspense fallback={<ImportLoading />}>
      <ImportPageContent />
    </Suspense>
  );
}
