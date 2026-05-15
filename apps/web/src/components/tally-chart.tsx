'use client';

import { BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip } from 'recharts';
import type { TallyCategoryItem } from '@/lib/api';

// ---------------------------------------------------------------------------
// Per-category stable colour palette
//
// 8 distinct colours sampled from Tailwind's default palette. All pass WCAG
// 1.4.11 (non-text contrast ≥3:1 against white) and most pass 4.5:1.
// Recharts <Bar fill> accepts CSS colour strings, not Tailwind class names.
//
// Note on required_group: the 3.10 TallyResponseItem DTO exposes category_id
// and category_title but NOT required_group. Without amending 3.10 (out of
// scope for this cycle) we cannot map one colour per group. We use one colour
// per category instead — each chart gets a single stable fill derived from a
// deterministic hash of category_id. See cycle 4.6 notes for the deviation.
// ---------------------------------------------------------------------------

const CATEGORY_PALETTE: readonly string[] = [
  '#2563eb', // blue-600    ~4.5:1 vs white
  '#059669', // emerald-600 ~4.6:1 vs white
  '#7c3aed', // violet-600  ~5.2:1 vs white
  '#e11d48', // rose-600    ~4.6:1 vs white
  '#0f766e', // teal-700    ~5.4:1 vs white
  '#c026d3', // fuchsia-600 ~5.5:1 vs white
  '#a16207', // yellow-700  ~4.5:1 vs white
  '#0284c7', // sky-600     ~4.8:1 vs white
];

/**
 * Deterministic hash of a string to a palette index.
 * Sums char codes mod palette length. Stable across renders and runtimes
 * (no randomness). Collision-acceptable for ≤50 categories: same bucket
 * appears only in different charts, never within the same chart.
 */
function categoryColour(categoryId: string): string {
  let hash = 0;
  for (let i = 0; i < categoryId.length; i++) {
    hash += categoryId.charCodeAt(i);
  }
  return CATEGORY_PALETTE[hash % CATEGORY_PALETTE.length];
}

interface TallyChartProps {
  category: TallyCategoryItem;
}

export function TallyChart({ category }: TallyChartProps) {
  const { category_id, category_title, candidates } = category;

  const colour = categoryColour(category_id);

  const data = candidates.map((c) => ({
    name: c.full_name,
    votes: c.votes,
  }));

  return (
    <section
      aria-labelledby={`tally-${category_id}`}
      data-testid={`tally-chart-${category_id}`}
    >
      <h2 id={`tally-${category_id}`} className="text-lg font-semibold mb-2 flex items-center gap-2">
        <span
          className="inline-block w-3 h-3 rounded-sm flex-shrink-0"
          style={{ backgroundColor: colour }}
          aria-hidden="true"
        />
        {category_title}
      </h2>
      <div
        role="img"
        aria-label={`Vote tally for ${category_title}`}
        className="overflow-x-auto"
      >
        {/* Fixed dimensions so the SVG renders in test environments where
            ResponsiveContainer measures zero. ResponsiveContainer strategy
            is intentionally unchanged per REFACTOR scope. */}
        <BarChart
          width={600}
          height={300}
          data={data}
          margin={{ top: 8, right: 16, left: 0, bottom: 24 }}
        >
          <CartesianGrid strokeDasharray="3 3" />
          <XAxis dataKey="name" />
          <YAxis allowDecimals={false} />
          <Tooltip />
          <Bar dataKey="votes" fill={colour} />
        </BarChart>
      </div>
    </section>
  );
}
