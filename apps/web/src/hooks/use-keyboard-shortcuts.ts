'use client';

import { useEffect, useRef } from 'react';

interface KeyboardShortcutsOptions {
  enabled?: boolean;
}

/**
 * Attaches a `keydown` listener on `window` that dispatches to `handlers`
 * by `event.key` (case-sensitive, then lower-cased fallback).
 *
 * Guards:
 * - Skips when `opts.enabled` is explicitly `false`.
 * - Skips when any modifier key (Ctrl / Meta / Alt) is pressed.
 * - Skips when the event target is an INPUT, TEXTAREA, or contenteditable
 *   element so typing into form fields is never intercepted.
 *
 * The listener is removed on unmount (cleanup returned from `useEffect`).
 */
export function useKeyboardShortcuts(
  handlers: Record<string, () => void>,
  opts?: KeyboardShortcutsOptions,
): void {
  // Keep a stable ref so the effect closure always sees the latest handlers
  // object without needing to re-attach the listener on every render.
  const handlersRef = useRef(handlers);
  handlersRef.current = handlers;

  const enabled = opts?.enabled !== false;

  useEffect(() => {
    if (!enabled) return;

    function onKeyDown(event: KeyboardEvent): void {
      // Modifier guard — OS-level shortcuts (Cmd+…, Ctrl+…, Alt+…) must pass through.
      if (event.ctrlKey || event.metaKey || event.altKey) return;

      // Form-field guard — do not intercept keys typed into inputs / editable content.
      const target = event.target;
      if (target instanceof HTMLElement) {
        const tag = target.tagName;
        if (tag === 'INPUT' || tag === 'TEXTAREA' || target.isContentEditable) {
          return;
        }
      }

      // Case-sensitive lookup first, then lower-cased fallback.
      const handler =
        handlersRef.current[event.key] ??
        handlersRef.current[event.key.toLowerCase()];

      if (handler) handler();
    }

    window.addEventListener('keydown', onKeyDown);
    return () => {
      window.removeEventListener('keydown', onKeyDown);
    };
  }, [enabled]);
}
