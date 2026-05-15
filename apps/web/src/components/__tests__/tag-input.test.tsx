import { describe, test, expect, beforeEach, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { TagInput } from '../tag-input';

// Mock next/navigation (if used by TagInput)
vi.mock('next/navigation', () => ({
  useRouter: () => ({
    push: vi.fn(),
    replace: vi.fn(),
    refresh: vi.fn(),
    back: vi.fn(),
    forward: vi.fn(),
    prefetch: vi.fn(),
  }),
}));

describe('TagInput', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  test('AddGroupTag input appends tag to groups[]', async () => {
    const user = userEvent.setup();
    const onChangeSpy = vi.fn();

    render(
      <TagInput
        initialTags={[]}
        onChange={onChangeSpy}
        label="Group Tags"
      />
    );

    // Find the input field
    const input = screen.getByLabelText(/group tags/i) as HTMLInputElement;

    // User types 'M' then presses Enter
    await user.type(input, 'M');
    await user.keyboard('{Enter}');

    // Assert onChange was called with ['M']
    expect(onChangeSpy).toHaveBeenCalledWith(['M']);

    // Clear the mock for the next assertion
    onChangeSpy.mockClear();

    // User types 'F' then presses Enter
    await user.type(input, 'F');
    await user.keyboard('{Enter}');

    // Assert onChange was called with ['M', 'F']
    // Note: the second call should include both M and F if the component
    // maintains internal state, or the spy should show the expected transition
    expect(onChangeSpy).toHaveBeenCalledWith(['M', 'F']);
  });

  test('AddGroupTag rejects duplicate tag', async () => {
    const user = userEvent.setup();
    const onChangeSpy = vi.fn();

    render(
      <TagInput
        initialTags={['M']}
        onChange={onChangeSpy}
        label="Group Tags"
      />
    );

    // Find the input field
    const input = screen.getByLabelText(/group tags/i) as HTMLInputElement;

    // User types 'M' (duplicate) then presses Enter
    await user.type(input, 'M');
    await user.keyboard('{Enter}');

    // Assert onChange was NOT called (dedup at input boundary)
    expect(onChangeSpy).not.toHaveBeenCalled();

    // Assert an inline error/message renders about the duplicate
    // Use role="alert" for accessibility; fallback to text if component uses a different pattern
    const alertElement =
      screen.queryByRole('alert') ||
      screen.queryByText(/duplicate|already|exists/i);

    expect(alertElement).toBeInTheDocument();
  });
});
