'use client';

import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ApiError,
  BulkCategoryItem,
  BulkValidationProblemDetails,
  bulkCreateCategories,
  extractCategoriesFromImage,
  extractCategoriesFromTemplate,
} from '@/lib/api';
import {
  CategoryConfirmTable,
  CategoryRow,
} from '@/components/category-confirm-table';

interface ImportFlowProps {
  electionId: string;
}

type UploadStatus = 'idle' | 'uploading' | 'done' | 'error';

// ---------------------------------------------------------------------------
// Step indicator
// ---------------------------------------------------------------------------

interface StepIndicatorProps {
  currentStep: 1 | 2 | 3;
}

function StepIndicator({ currentStep }: StepIndicatorProps) {
  const steps: { label: string; step: 1 | 2 | 3 }[] = [
    { label: 'Pick file', step: 1 },
    { label: 'Review categories', step: 2 },
    { label: 'Save', step: 3 },
  ];

  return (
    <nav aria-label="Import steps">
      <ol className="flex items-center gap-4 mb-6">
        {steps.map(({ label, step }) => {
          const isActive = step === currentStep;
          const isDone = step < currentStep;
          return (
            <li key={step} className="flex items-center gap-2">
              <span
                className={[
                  'inline-flex h-7 w-7 items-center justify-center rounded-full text-sm font-semibold',
                  isActive
                    ? 'bg-blue-600 text-white'
                    : isDone
                    ? 'bg-green-500 text-white'
                    : 'bg-gray-200 text-gray-500 dark:bg-gray-700 dark:text-gray-400',
                ].join(' ')}
                aria-current={isActive ? 'step' : undefined}
              >
                {step}
              </span>
              <span
                className={[
                  'text-sm',
                  isActive
                    ? 'font-semibold text-blue-600 dark:text-blue-400'
                    : isDone
                    ? 'text-green-600 dark:text-green-400'
                    : 'text-gray-400 dark:text-gray-500',
                ].join(' ')}
              >
                {label}
              </span>
              {step < 3 && (
                <span className="text-gray-300 dark:text-gray-600" aria-hidden="true">
                  /
                </span>
              )}
            </li>
          );
        })}
      </ol>
    </nav>
  );
}

// ---------------------------------------------------------------------------
// Loading skeleton — shown while uploadStatus === 'uploading'
// ---------------------------------------------------------------------------

function TableSkeleton() {
  return (
    <div className="animate-pulse space-y-2" aria-label="Loading categories">
      {[0, 1, 2].map((i) => (
        <div key={i} className="flex gap-4">
          <div className="h-8 flex-1 rounded bg-gray-200 dark:bg-gray-700" />
          <div className="h-8 w-32 rounded bg-gray-200 dark:bg-gray-700" />
        </div>
      ))}
    </div>
  );
}

// ---------------------------------------------------------------------------
// Dismissible alert — inline toast replacement
// ---------------------------------------------------------------------------

interface AlertProps {
  message: string;
  onDismiss: () => void;
  onRetry?: () => void;
}

function DismissibleAlert({ message, onDismiss, onRetry }: AlertProps) {
  return (
    <div role="alert" className="flex items-start gap-3 rounded border border-red-300 bg-red-50 p-3 text-red-800 dark:border-red-700 dark:bg-red-950 dark:text-red-200">
      <span className="flex-1 text-sm">{message}</span>
      {onRetry && (
        <button
          type="button"
          onClick={onRetry}
          className="text-sm font-medium underline hover:no-underline"
        >
          Retry
        </button>
      )}
      <button
        type="button"
        aria-label="Dismiss error"
        onClick={onDismiss}
        className="text-sm font-medium leading-none"
      >
        &times;
      </button>
    </div>
  );
}

// ---------------------------------------------------------------------------
// ImportFlow
// ---------------------------------------------------------------------------

export function ImportFlow({ electionId }: ImportFlowProps) {
  const [extractedRows, setExtractedRows] = useState<CategoryRow[]>([]);
  const [isPartial, setIsPartial] = useState(false);
  const [isDirty, setIsDirty] = useState(false);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [perRowErrors, setPerRowErrors] = useState<Map<number, string>>(new Map());
  const [uploadStatus, setUploadStatus] = useState<UploadStatus>('idle');
  const [saved, setSaved] = useState(false);

  // Keep the last-used file ref so the retry button can replay the upload.
  const lastFileRef = useRef<File | null>(null);

  // beforeunload guard — register when isDirty, clean up when not
  useEffect(() => {
    if (!isDirty) return;

    function handleBeforeUnload(event: BeforeUnloadEvent) {
      event.preventDefault();
      event.returnValue = 'You have unsaved changes. Leave anyway?';
    }

    window.addEventListener('beforeunload', handleBeforeUnload);
    return () => {
      window.removeEventListener('beforeunload', handleBeforeUnload);
    };
  }, [isDirty]);

  // Derived step
  const currentStep: 1 | 2 | 3 = saved ? 3 : extractedRows.length > 0 ? 2 : 1;

  // ---------------------------------------------------------------------------
  // Handlers
  // ---------------------------------------------------------------------------

  async function runExtract(file: File) {
    setUploadStatus('uploading');
    setUploadError(null);
    setExtractedRows([]);
    setIsPartial(false);
    setPerRowErrors(new Map());
    setSaved(false);

    try {
      let result;
      if (file.type.startsWith('image/')) {
        result = await extractCategoriesFromImage(file);
      } else {
        result = await extractCategoriesFromTemplate(file);
      }
      setExtractedRows(result.categories);
      setIsPartial(result.partial ?? false);
      setIsDirty(false);
      setUploadStatus('done');
    } catch (err) {
      const message =
        err instanceof ApiError ? err.message : 'Failed to extract categories.';
      setUploadError(message);
      setUploadStatus('error');
    }
  }

  async function handleFileChange(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    lastFileRef.current = file;
    await runExtract(file);
  }

  function handleRetryUpload() {
    if (lastFileRef.current) {
      void runExtract(lastFileRef.current);
    }
  }

  function handleRedo() {
    if (isDirty) {
      const confirmed = window.confirm(
        'You have unsaved changes. Re-uploading will discard them. Continue?',
      );
      if (!confirmed) return;
    }
    setExtractedRows([]);
    setIsDirty(false);
    setPerRowErrors(new Map());
    setUploadStatus('idle');
    setUploadError(null);
    setSaveError(null);
    setSaved(false);
    lastFileRef.current = null;
  }

  // Stable reference so the child table's `useMemo([... , onChange])` does not
  // invalidate every render and remount cell <input> elements mid-keystroke.
  // Uses functional setPerRowErrors to read latest state without depending on it.
  const handleRowChange = useCallback(
    (idx: number, field: 'title' | 'required_group', value: string | null) => {
      setExtractedRows((prev) => {
        const next = [...prev];
        next[idx] = { ...next[idx], [field]: value };
        return next;
      });
      setIsDirty(true);
      setPerRowErrors((prev) => {
        if (!prev.has(idx)) return prev;
        const next = new Map(prev);
        next.delete(idx);
        return next;
      });
    },
    [],
  );

  async function handleSave() {
    setSaveError(null);
    setPerRowErrors(new Map());

    const categories: BulkCategoryItem[] = extractedRows.map((row, i) => ({
      title: row.title,
      required_group: row.required_group,
      display_order: i,
      required: false,
    }));

    try {
      await bulkCreateCategories(electionId, categories);
      setIsDirty(false);
      setSaved(true);
    } catch (err) {
      if (err instanceof ApiError && err.status === 422) {
        const pd = err.problemDetails as BulkValidationProblemDetails | null;
        if (pd?.errors && Array.isArray(pd.errors) && pd.errors.length > 0) {
          const errMap = new Map<number, string>();
          for (const item of pd.errors) {
            if (item.index >= 0) {
              errMap.set(item.index, item.message);
            }
          }
          setPerRowErrors(errMap);
          return;
        }
      }
      const message =
        err instanceof ApiError ? err.message : 'Failed to save categories.';
      setSaveError(message);
    }
  }

  // ---------------------------------------------------------------------------
  // Render
  // ---------------------------------------------------------------------------

  return (
    <div>
      <StepIndicator currentStep={currentStep} />

      {/* Step 1 — file picker */}
      <div>
        <input
          type="file"
          role="button"
          aria-label="Upload image"
          accept="image/jpeg,image/png,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
          onChange={handleFileChange}
        />

        {uploadStatus === 'uploading' && <TableSkeleton />}

        {uploadError && (
          <DismissibleAlert
            message={uploadError}
            onDismiss={() => setUploadError(null)}
            onRetry={handleRetryUpload}
          />
        )}
      </div>

      {/* Steps 2 + 3 — review and save */}
      {extractedRows.length > 0 && (
        <>
          <button type="button" onClick={handleRedo} className="text-sm underline">
            Re-upload file
          </button>

          {isPartial && (
            <div role="alert" aria-label="Some categories may be missing — please review" className="rounded border border-yellow-300 bg-yellow-50 p-3 text-sm text-yellow-800 dark:border-yellow-700 dark:bg-yellow-950 dark:text-yellow-200">
              Some categories may be missing — please review
            </div>
          )}

          <CategoryConfirmTable
            rows={extractedRows}
            onChange={handleRowChange}
            perRowErrors={perRowErrors}
          />

          {saveError && (
            <DismissibleAlert
              message={saveError}
              onDismiss={() => setSaveError(null)}
            />
          )}
          {saved && <p>Categories saved successfully.</p>}

          <button type="button" onClick={handleSave}>
            Save
          </button>
        </>
      )}
    </div>
  );
}
