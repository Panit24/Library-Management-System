import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '@/api/apiError';
import { authApi } from '@/api/endpoints';
import { page, renderWithProviders } from '@/test/renderWithProviders';
import { LoginPage } from './LoginPage';

vi.mock('@/api/endpoints', () => ({ authApi: { login: vi.fn(), register: vi.fn(), me: vi.fn() } }));

const routes = [page(<LoginPage />, '/login'), page(<h1>Dashboard</h1>, '/')];

describe('LoginPage', () => {
  it('validates required fields before calling the API', async () => {
    renderWithProviders(routes, '/login');

    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByText('Email is required.')).toBeInTheDocument();
    expect(screen.getByText('Password is required.')).toBeInTheDocument();
    expect(authApi.login).not.toHaveBeenCalled();
  });

  it('shows the server message on invalid credentials', async () => {
    vi.mocked(authApi.login).mockRejectedValue(new ApiError('Invalid email or password.', 401));
    renderWithProviders(routes, '/login');

    await userEvent.type(screen.getByLabelText('Email'), 'alice@library.local');
    await userEvent.type(screen.getByLabelText('Password'), 'wrong');
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid email or password.');
  });

  it('stores the session and navigates to the dashboard on success', async () => {
    vi.mocked(authApi.login).mockResolvedValue({
      accessToken: 'token',
      expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
      user: { id: 1, email: 'alice@library.local', firstName: 'Alice', lastName: 'J', fullName: 'Alice J', role: 'Member', isActive: true, createdAt: '' },
    });
    renderWithProviders(routes, '/login');

    await userEvent.type(screen.getByLabelText('Email'), 'alice@library.local');
    await userEvent.type(screen.getByLabelText('Password'), 'Member123!');
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeInTheDocument();
    await waitFor(() => expect(sessionStorage.getItem('lms.auth')).toContain('token'));
  });
});
