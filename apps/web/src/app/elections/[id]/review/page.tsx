'use client';

import { useParams } from 'next/navigation';
import { ReviewQueue } from '@/components/review/review-queue';

export default function ReviewPage() {
  const { id } = useParams<{ id: string }>();

  return (
    <main className="container mx-auto p-6 max-w-5xl">
      <h1 className="text-2xl font-semibold mb-6">Review Queue</h1>
      <ReviewQueue electionId={id} />
    </main>
  );
}
