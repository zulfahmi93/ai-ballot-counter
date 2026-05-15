'use client';

import { useMemo } from 'react';
import {
  createColumnHelper,
  flexRender,
  getCoreRowModel,
  useReactTable,
} from '@tanstack/react-table';

export interface CategoryRow {
  title: string;
  required_group: string | null;
}

interface CategoryConfirmTableProps {
  rows: CategoryRow[];
  onChange: (idx: number, field: 'title' | 'required_group', value: string | null) => void;
  perRowErrors?: Map<number, string>;
}

const columnHelper = createColumnHelper<CategoryRow>();

export function CategoryConfirmTable({
  rows,
  onChange,
  perRowErrors,
}: CategoryConfirmTableProps) {
  // `columns` MUST be referentially stable across renders that don't change
  // the cell-render closures' deps. Otherwise TanStack treats each render's
  // columns as new, which forces flexRender to remount cell <input> elements
  // every keystroke — userEvent.type then writes to a stale DOM node and the
  // editable-cell tests see empty values.
  const columns = useMemo(
    () => [
      columnHelper.accessor('title', {
        header: 'Title',
        cell: ({ row, getValue }) => {
          const idx = row.index;
          const errorMessage = perRowErrors?.get(idx);
          const titleInputId = `title-input-${idx}`;
          const errorId = errorMessage ? `row-error-${idx}` : undefined;
          return (
            <>
              <label htmlFor={titleInputId}>{getValue()}</label>
              <input
                id={titleInputId}
                type="text"
                value={getValue() as string}
                aria-describedby={errorId}
                onChange={(e) => onChange(idx, 'title', e.target.value)}
              />
              {errorMessage && (
                <p role="alert" id={errorId}>
                  {errorMessage}
                </p>
              )}
            </>
          );
        },
      }),
      columnHelper.accessor('required_group', {
        header: 'Required Group',
        cell: ({ row, getValue }) => {
          const idx = row.index;
          return (
            <input
              type="text"
              value={(getValue() as string | null) ?? ''}
              aria-label={`Required group for row ${idx + 1}`}
              onChange={(e) => {
                const val = e.target.value;
                onChange(idx, 'required_group', val === '' ? null : val);
              }}
            />
          );
        },
      }),
    ],
    [perRowErrors, onChange],
  );

  const table = useReactTable({
    data: rows,
    columns,
    getCoreRowModel: getCoreRowModel(),
  });

  return (
    <table>
      <thead>
        {table.getHeaderGroups().map((headerGroup) => (
          <tr key={headerGroup.id}>
            {headerGroup.headers.map((header) => (
              <th key={header.id}>
                {flexRender(header.column.columnDef.header, header.getContext())}
              </th>
            ))}
          </tr>
        ))}
      </thead>
      <tbody>
        {table.getRowModel().rows.map((row) => (
          <tr key={row.id}>
            {row.getVisibleCells().map((cell) => (
              <td key={cell.id}>
                {flexRender(cell.column.columnDef.cell, cell.getContext())}
              </td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  );
}
