'use client';

import { useParams } from 'next/navigation';
import { useQuery, useMutation } from '@tanstack/react-query';
import { getTally, exportCsv } from '@/lib/api';
import { TallyChart } from '@/components/tally-chart';

export default function TallyPage() {
  const params = useParams();
  const electionId = params.id as string;

  const { data: tally, isPending, isError } = useQuery({
    queryKey: ['tally', electionId],
    queryFn: () => getTally(electionId),
    enabled: !!electionId,
  });

  const exportMutation = useMutation({
    mutationFn: () => exportCsv(electionId),
  });

  if (isPending) {
    return (
      <main className="container mx-auto p-6 max-w-4xl">
        <div className="animate-pulse space-y-6" aria-label="Loading tally">
          {/* Page title + total-votes badge shimmer */}
          <div className="flex items-center gap-4">
            <div className="h-8 bg-gray-200 rounded w-24" />
            <div className="h-6 bg-gray-200 rounded-full w-12" />
          </div>
          {/* Two chart-shaped skeletons — heading line + chart-area block */}
          {[0, 1].map((i) => (
            <div key={i} className="space-y-2">
              <div className="h-5 bg-gray-200 rounded w-48" />
              <div className="h-64 bg-gray-200 rounded" />
            </div>
          ))}
        </div>
      </main>
    );
  }

  if (isError) {
    return (
      <main className="container mx-auto p-6 max-w-4xl">
        <p role="alert" className="text-red-600">
          Failed to load tally data. Please try again.
        </p>
      </main>
    );
  }

  if (!tally || tally.length === 0) {
    return (
      <main className="container mx-auto p-6 max-w-4xl">
        <p data-testid="tally-empty-state" className="text-gray-500">
          No tally votes yet.
        </p>
      </main>
    );
  }

  const totalVotes = tally.reduce(
    (sum, category) =>
      sum + category.candidates.reduce((s, c) => s + c.votes, 0),
    0,
  );

  return (
    <main className="container mx-auto p-6 max-w-4xl">
      <div className="flex items-center gap-4 mb-6">
        <h1 className="text-2xl font-semibold">Tally</h1>
        <span
          data-testid="tally-total-votes"
          className="inline-flex items-center px-3 py-1 rounded-full bg-blue-100 text-blue-800 text-sm font-medium"
        >
          {totalVotes}
        </span>
      </div>

      <div className="space-y-8 mb-8">
        {tally.map((category) => (
          <TallyChart key={category.category_id} category={category} />
        ))}
      </div>

      <div className="flex items-center gap-3">
        <button
          type="button"
          onClick={() => exportMutation.mutate()}
          disabled={exportMutation.isPending}
          className="px-4 py-2 bg-green-600 text-white rounded text-sm hover:bg-green-700 disabled:opacity-50"
        >
          {exportMutation.isPending ? 'Exporting…' : 'Export CSV'}
        </button>
        {exportMutation.isError && (
          <p role="alert" className="text-sm text-red-600">
            Export failed. Please try again.
          </p>
        )}
      </div>
    </main>
  );
}
