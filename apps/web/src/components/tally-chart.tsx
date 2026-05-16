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
// Palette key (Cycle 3.10 amendment): when required_group is non-null, all
// categories in the same group share the same palette slot so related
// categories are visually grouped. When required_group is null the slot is
// derived from category_id instead (original behaviour, stable fallback).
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
 * (no randomness). Collision-acceptable for ≤50 categories.
 */
function hashToIndex(key: string): number {
  let hash = 0;
  for (let i = 0; i < key.length; i++) {
    hash += key.charCodeAt(i);
  }
  return hash % CATEGORY_PALETTE.length;
}

/**
 * Resolve colour for a category.
 * Bucket by required_group when present; fall back to category_id otherwise.
 * This ensures all categories that share a required_group get the same colour.
 */
function categoryColour(categoryId: string, requiredGroup: string | null | undefined): string {
  const key = requiredGroup != null ? requiredGroup : categoryId;
  return CATEGORY_PALETTE[hashToIndex(key)];
}

interface TallyChartProps {
  category: TallyCategoryItem;
}

export function TallyChart({ category }: TallyChartProps) {
  const { category_id, category_title, required_group, candidates } = category;

  const colour = categoryColour(category_id, required_group);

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
          data-testid="colour-swatch"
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
