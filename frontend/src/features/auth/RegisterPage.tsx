import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { Link as RouterLink, Navigate, useNavigate } from 'react-router';
import { Alert, Box, Button, Link, Stack, TextField, Typography } from '@mui/material';
import { useAuth } from '@/auth/AuthContext';
import { applyServerErrors } from '@/utils/forms';
import { AuthCard } from './AuthCard';
import { registerSchema, type RegisterForm } from './schemas';

export function RegisterPage() {
  const { register: registerAccount, isAuthenticated } = useAuth();
  const navigate = useNavigate();
  const [error, setError] = useState<string | null>(null);
  const { register, handleSubmit, setError: setFieldError, formState: { errors, isSubmitting } } =
    useForm<RegisterForm>({ resolver: zodResolver(registerSchema) });

  if (isAuthenticated) return <Navigate to="/" replace />;

  const onSubmit = handleSubmit(async ({ confirmPassword: _confirm, ...input }) => {
    setError(null);
    try {
      await registerAccount(input);
      navigate('/', { replace: true });
    } catch (e) {
      setError(applyServerErrors(e, setFieldError, ['email', 'password', 'firstName', 'lastName']));
    }
  });

  return (
    <AuthCard title="Create account">
      <Typography color="text.secondary" sx={{ mb: 2 }}>Members can search, borrow and return books.</Typography>
      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      <Box component="form" onSubmit={onSubmit} noValidate>
        <Stack spacing={2}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextField label="First name" autoComplete="given-name" fullWidth {...register('firstName')}
              error={!!errors.firstName} helperText={errors.firstName?.message} />
            <TextField label="Last name" autoComplete="family-name" fullWidth {...register('lastName')}
              error={!!errors.lastName} helperText={errors.lastName?.message} />
          </Stack>
          <TextField label="Email" type="email" autoComplete="email" fullWidth {...register('email')}
            error={!!errors.email} helperText={errors.email?.message} />
          <TextField label="Password" type="password" autoComplete="new-password" fullWidth {...register('password')}
            error={!!errors.password} helperText={errors.password?.message ?? '8+ characters with a letter and a digit.'} />
          <TextField label="Confirm password" type="password" autoComplete="new-password" fullWidth {...register('confirmPassword')}
            error={!!errors.confirmPassword} helperText={errors.confirmPassword?.message} />
          <Button type="submit" variant="contained" size="large" disabled={isSubmitting}>
            {isSubmitting ? 'Creating account…' : 'Create account'}
          </Button>
          <Typography variant="body2" textAlign="center">
            Already registered? <Link component={RouterLink} to="/login">Sign in</Link>
          </Typography>
        </Stack>
      </Box>
    </AuthCard>
  );
}
