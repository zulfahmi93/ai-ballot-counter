'use client';

import { useRouter } from 'next/navigation';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useMutation } from '@tanstack/react-query';
import { ElectionFormSchema, ElectionFormValues } from '@/lib/schemas/election';
import { createElection, ApiError, ValidationProblemDetails } from '@/lib/api';

interface ElectionFormProps {
  templateId: string;
}

export function ElectionForm({ templateId }: ElectionFormProps) {
  const router = useRouter();

  const {
    register,
    handleSubmit,
    formState: { errors },
    setError,
  } = useForm<ElectionFormValues>({
    resolver: zodResolver(ElectionFormSchema),
    defaultValues: { name: '', groupPolicy: 'strict' },
  });

  const { mutate, isPending } = useMutation({
    mutationFn: (values: ElectionFormValues) =>
      createElection({
        templateId,
        name: values.name,
        groupPolicy: values.groupPolicy,
      }),
    onSuccess: (data) => {
      router.push(`/elections/${data.election_id}`);
    },
    onError: (err) => {
      if (err instanceof ApiError && err.status === 422) {
        const pd = err.problemDetails as ValidationProblemDetails | null;
        const fieldErrors = pd?.errors;

        if (fieldErrors && Object.keys(fieldErrors).length > 0) {
          // Map wire snake_case keys → react-hook-form field names
          const fieldMap: Record<string, 'name' | 'groupPolicy'> = {
            name: 'name',
            group_policy: 'groupPolicy',
          };

          let hasKnownField = false;
          for (const [wireKey, messages] of Object.entries(fieldErrors)) {
            const formField = fieldMap[wireKey];
            if (formField && messages.length > 0) {
              setError(formField, { message: messages[0] });
              hasKnownField = true;
            }
          }

          if (!hasKnownField) {
            // Unknown fields — collect all messages and surface as root error
            const allMessages = Object.values(fieldErrors).flat();
            setError('root', {
              message: allMessages[0] ?? 'Validation failed.',
            });
          }
          return;
        }
      }

      const message =
        err instanceof ApiError
          ? err.message
          : 'An unexpected error occurred. Please try again.';
      setError('root', { message });
    },
  });

  const onSubmit = (values: ElectionFormValues) => mutate(values);

  return (
    <form onSubmit={handleSubmit(onSubmit)} noValidate>
      <div>
        <label htmlFor="election-name">Name</label>
        <input
          id="election-name"
          type="text"
          {...register('name')}
          aria-describedby={errors.name ? 'name-error' : undefined}
        />
        {errors.name && (
          <p id="name-error" role="alert">
            {errors.name.message}
          </p>
        )}
      </div>

      <fieldset>
        <legend>Group policy</legend>
        <p>
          <strong>Strict:</strong> API pre-filters candidates to eligible only before
          sending to OCR.
          <br />
          <strong>Permissive:</strong> all sent to OCR; group mismatch &#8594; NeedsReview.
        </p>
        <label>
          <input type="radio" value="strict" {...register('groupPolicy')} />
          Strict
        </label>
        <label>
          <input type="radio" value="permissive" {...register('groupPolicy')} />
          Permissive
        </label>
      </fieldset>

      {errors.root && (
        <p role="alert">{errors.root.message}</p>
      )}

      <button type="submit" disabled={isPending}>
        {isPending ? 'Saving…' : 'Create election'}
      </button>
    </form>
  );
}
