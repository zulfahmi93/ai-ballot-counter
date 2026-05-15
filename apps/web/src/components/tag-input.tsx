'use client';

import { useState, useId } from 'react';

interface TagInputProps {
  initialTags: string[];
  onChange: (tags: string[]) => void;
  label: string;
  variant?: 'group' | 'alias';
}

const CHIP_CLASS: Record<'group' | 'alias', string> = {
  group: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full bg-blue-100 text-blue-800 text-sm',
  alias: 'inline-flex items-center gap-1 px-2 py-0.5 rounded-full bg-purple-100 text-purple-800 text-sm',
};

export function TagInput({
  initialTags,
  onChange,
  label,
  variant = 'group',
}: TagInputProps) {
  const inputId = useId();
  const [tags, setTags] = useState<string[]>(initialTags);
  const [inputValue, setInputValue] = useState('');
  const [duplicateTag, setDuplicateTag] = useState<string | null>(null);

  const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.key !== 'Enter') return;
    // Prevent form submission if TagInput is inside a <form>.
    e.preventDefault();

    const trimmed = inputValue.trim();
    if (!trimmed) return;

    if (tags.includes(trimmed)) {
      setDuplicateTag(trimmed);
      return;
    }

    const newTags = [...tags, trimmed];
    setTags(newTags);
    onChange(newTags);
    setInputValue('');
    setDuplicateTag(null);
  };

  const handleChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    setInputValue(e.target.value);
    // Clear the duplicate alert as soon as the user starts editing again.
    if (duplicateTag !== null) {
      setDuplicateTag(null);
    }
  };

  const removeTag = (tag: string) => {
    const newTags = tags.filter((t) => t !== tag);
    setTags(newTags);
    onChange(newTags);
  };

  const chipClass = CHIP_CLASS[variant];

  return (
    <div>
      <label htmlFor={inputId}>{label}</label>
      <div className="flex flex-wrap gap-1 mt-1">
        {tags.map((tag) => (
          <span
            key={tag}
            className={chipClass}
            data-testid={`${variant}-chip`}
          >
            {tag}
            <button
              type="button"
              onClick={() => removeTag(tag)}
              aria-label={`Remove ${tag}`}
              className="ml-1 text-xs leading-none"
            >
              ×
            </button>
          </span>
        ))}
      </div>
      <input
        id={inputId}
        type="text"
        value={inputValue}
        onChange={handleChange}
        onKeyDown={handleKeyDown}
        className="mt-1 block w-full border border-gray-300 rounded px-2 py-1 text-sm"
        placeholder={`Add ${variant} tag and press Enter`}
      />
      {duplicateTag !== null && (
        <p role="alert" className="mt-1 text-sm text-red-600">
          {duplicateTag} is already in the list
        </p>
      )}
    </div>
  );
}
