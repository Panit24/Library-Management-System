import { z } from 'zod';

// Mirrors the API's rules for instant feedback (the API validates again; it is the source of truth).
export const loginSchema = z.object({
  email: z.string().trim().min(1, 'Email is required.'),
  password: z.string().min(1, 'Password is required.'),
});
export type LoginForm = z.infer<typeof loginSchema>;

export const passwordRule = z
  .string()
  .min(8, 'At least 8 characters.')
  .max(72, 'At most 72 characters.')
  .regex(/[A-Za-z]/, 'Must contain a letter.')
  .regex(/[0-9]/, 'Must contain a digit.');

export const registerSchema = z
  .object({
    firstName: z.string().trim().min(1, 'First name is required.').max(100),
    lastName: z.string().trim().min(1, 'Last name is required.').max(100),
    email: z.email('Enter a valid email address.').max(254),
    password: passwordRule,
    confirmPassword: z.string(),
  })
  .refine((v) => v.password === v.confirmPassword, { path: ['confirmPassword'], message: 'Passwords do not match.' });
export type RegisterForm = z.infer<typeof registerSchema>;
