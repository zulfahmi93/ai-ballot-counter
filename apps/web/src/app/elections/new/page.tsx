'use client';

import { Suspense } from 'react';
import Link from 'next/link';
import { useSearchParams } from 'next/navigation';
import { ElectionForm } from '@/components/election-form';

function NewElectionLoading() {
  return (
    <main>
      <p>Loading…</p>
    </main>
  );
}

function NewElectionPageContent() {
  const searchParams = useSearchParams();
  const templateId = searchParams.get('template_id');

  if (!templateId) {
    return (
      <main>
        <p>No template selected. <Link href="/elections">Go back to elections</Link>.</p>
      </main>
    );
  }

  return (
    <main>
      <h1>New election</h1>
      <ElectionForm templateId={templateId} />
    </main>
  );
}

export default function NewElectionPage() {
  return (
    <Suspense fallback={<NewElectionLoading />}>
      <NewElectionPageContent />
    </Suspense>
  );
}
