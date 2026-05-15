'use client';

import { useState, use } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createCandidate } from '@/lib/api';
import type { CandidateResponse } from '@/lib/api';
import { CandidateTable } from '@/components/candidate-table';
import { TagInput } from '@/components/tag-input';

// ---------------------------------------------------------------------------
// In Next.js 16 (App Router), dynamic-route params are a Promise.
// Client components receive them as a Promise prop and must use React.use() to
// read the resolved value synchronously.
// ---------------------------------------------------------------------------

interface PageProps {
  params: Promise<{ id: string }>;
}

export default function CandidatesPage({ params }: PageProps) {
  const { id: electionId } = use(params);
  return <CandidatesPageContent electionId={electionId} />;
}

// ---------------------------------------------------------------------------
// CandidatesPageContent — hosts the add-candidate form + the table.
// Extracted so CandidatesPage stays lean (one React.use call → delegate).
// ---------------------------------------------------------------------------

function CandidatesPageContent({ electionId }: { electionId: string }) {
  const queryClient = useQueryClient();

  const [fullName, setFullName] = useState('');
  const [groups, setGroups] = useState<string[]>([]);
  const [aliases, setAliases] = useState<string[]>([]);
  const [formError, setFormError] = useState<string | null>(null);

  const addMutation = useMutation({
    mutationFn: () =>
      createCandidate(electionId, { fullName: fullName.trim(), groups, aliases }),
    onMutate: async () => {
      // Generate a stable id for this specific optimistic row so onSuccess can
      // replace exactly this row — not any other concurrent optimistic entry.
      // crypto.randomUUID() is available in all modern browsers and happy-dom.
      const optimisticId = `optimistic-${crypto.randomUUID()}`;
      const optimistic: CandidateResponse = {
        candidate_id: optimisticId,
        full_name: fullName.trim(),
        groups,
        aliases,
      };
      const snapshot = queryClient.getQueryData<CandidateResponse[]>(['candidates', electionId]);
      queryClient.setQueryData<CandidateResponse[]>(['candidates', electionId], (old) =>
        old ? [...old, optimistic] : [optimistic],
      );
      return { snapshot, optimisticId };
    },
    onError: (_err, _vars, context) => {
      if (context?.snapshot) {
        queryClient.setQueryData(['candidates', electionId], context.snapshot);
      }
      setFormError('Failed to add candidate. Please try again.');
    },
    onSuccess: (newCandidate, _vars, context) => {
      // Replace only the specific optimistic row that this mutation created.
      queryClient.setQueryData<CandidateResponse[]>(['candidates', electionId], (old) => {
        if (!old) return [newCandidate];
        return old.map((c) => (c.candidate_id === context.optimisticId ? newCandidate : c));
      });
      // Reset form.
      setFullName('');
      setGroups([]);
      setAliases([]);
      setFormError(null);
    },
  });

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!fullName.trim()) {
      setFormError('Full name is required.');
      return;
    }
    setFormError(null);
    addMutation.mutate();
  };

  return (
    <main className="container mx-auto p-6 max-w-3xl">
      <h1 className="text-2xl font-semibold mb-6">Candidates</h1>

      <section aria-labelledby="add-candidate-heading" className="mb-8">
        <h2 id="add-candidate-heading" className="text-lg font-medium mb-3">
          Add candidate
        </h2>

        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label htmlFor="candidate-full-name" className="block text-sm font-medium mb-1">
              Full name
            </label>
            <input
              id="candidate-full-name"
              type="text"
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              className="block w-full border border-gray-300 rounded px-3 py-1.5 text-sm"
              placeholder="e.g. Alice Johnson"
            />
          </div>

          <TagInput
            label="Groups"
            initialTags={groups}
            onChange={setGroups}
            variant="group"
          />

          <TagInput
            label="Aliases"
            initialTags={aliases}
            onChange={setAliases}
            variant="alias"
          />

          {formError && (
            <p role="alert" className="text-sm text-red-600">
              {formError}
            </p>
          )}

          <button
            type="submit"
            disabled={addMutation.isPending}
            className="px-4 py-2 bg-blue-600 text-white rounded text-sm hover:bg-blue-700 disabled:opacity-50"
          >
            {addMutation.isPending ? 'Adding…' : 'Add candidate'}
          </button>
        </form>
      </section>

      <section aria-labelledby="candidate-list-heading">
        <h2 id="candidate-list-heading" className="text-lg font-medium mb-3">
          Candidate list
        </h2>
        <CandidateTable electionId={electionId} />
      </section>
    </main>
  );
}
