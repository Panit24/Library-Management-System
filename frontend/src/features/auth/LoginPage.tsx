import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { Link as RouterLink, Navigate, useLocation, useNavigate } from 'react-router';
import { Alert, Box, Button, Link, Stack, TextField, Typography } from '@mui/material';
import { useAuth } from '@/auth/AuthContext';
import { ApiError } from '@/api/apiError';
import { AuthCard } from './AuthCard';
import { loginSchema, type LoginForm } from './schemas';

export function LoginPage() {
  const { login, isAuthenticated, sessionExpired } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const from = (location.state as { from?: string } | null)?.from ?? '/';
  const [error, setError] = useState<string | null>(null);
  const { register, handleSubmit, formState: { errors, isSubmitting } } = useForm<LoginForm>({ resolver: zodResolver(loginSchema) });

  if (isAuthenticated) return <Navigate to={from} replace />;

  const onSubmit = handleSubmit(async ({ email, password }) => {
    setError(null);
    try {
      await login(email, password);
      navigate(from, { replace: true });
    } catch (e) {
      setError(ApiError.from(e).message);
    }
  });

  return (
    <AuthCard title="Sign in">
      <Typography color="text.secondary" sx={{ mb: 2 }}>Welcome back to the library.</Typography>
      {sessionExpired && !error && <Alert severity="info" sx={{ mb: 2 }}>Your session has ended. Please sign in again.</Alert>}
      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      <Box component="form" onSubmit={onSubmit} noValidate>
        <Stack spacing={2}>
          <TextField label="Email" type="email" autoComplete="email" autoFocus fullWidth
            {...register('email')} error={!!errors.email} helperText={errors.email?.message} />
          <TextField label="Password" type="password" autoComplete="current-password" fullWidth
            {...register('password')} error={!!errors.password} helperText={errors.password?.message} />
          <Button type="submit" variant="contained" size="large" disabled={isSubmitting}>
            {isSubmitting ? 'Signing in…' : 'Sign in'}
          </Button>
          <Typography variant="body2" textAlign="center">
            New here? <Link component={RouterLink} to="/register">Create a member account</Link>
          </Typography>
        </Stack>
      </Box>
    </AuthCard>
  );
}
