type RosakReason =
  | 'group_violation'
  | 'no_match'
  | 'illegible'
  | 'empty_required'
  | 'multi_name';

interface RosakBadgeProps {
  reason: RosakReason;
  className?: string;
}

const VARIANTS: Record<
  RosakReason,
  { label: string; classes: string; tooltip: string }
> = {
  group_violation: {
    label: 'Group Violation',
    classes: 'bg-amber-100 text-amber-900',
    tooltip: 'Candidate does not belong to the required group for this category.',
  },
  no_match: {
    label: 'No Match',
    classes: 'bg-red-100 text-red-900',
    tooltip: 'No candidate matched the written name.',
  },
  illegible: {
    label: 'Illegible',
    classes: 'bg-slate-100 text-slate-900',
    tooltip: 'Handwriting could not be read.',
  },
  empty_required: {
    label: 'Empty Required',
    classes: 'bg-orange-100 text-orange-900',
    tooltip: 'This required field was left blank.',
  },
  multi_name: {
    label: 'Multi Name',
    classes: 'bg-violet-100 text-violet-900',
    tooltip: 'Multiple names were detected in a single cell.',
  },
};

export function RosakBadge({ reason, className = '' }: RosakBadgeProps) {
  const { label, classes, tooltip } = VARIANTS[reason];
  return (
    <span
      className={`inline-flex items-center rounded px-2 py-0.5 text-xs font-medium ${classes} ${className}`}
      title={tooltip}
    >
      {label}
    </span>
  );
}
