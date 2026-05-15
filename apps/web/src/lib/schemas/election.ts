import { z } from 'zod';

export const ElectionFormSchema = z.object({
  name: z
    .string()
    .min(1, 'Name is required')
    .max(200, 'Name must be 200 characters or fewer'),
  groupPolicy: z.enum(['strict', 'permissive']),
});

export type ElectionFormValues = z.infer<typeof ElectionFormSchema>;
