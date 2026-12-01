import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { page, renderWithProviders } from '@/test/renderWithProviders';
import { RequireAuth } from './RequireAuth';
import { useAuth } from './AuthContext';

function signInAs(role: 'Admin' | 'Librarian' | 'Member') {
  sessionStorage.setItem('lms.auth', JSON.stringify({
    accessToken: 't',
    expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
    user: { id: 1, email: 'x@y.z', firstName: 'X', lastName: 'Y', fullName: 'X Y', role, isActive: true, createdAt: '' },
  }));
}

const routes = [
  page(<h1>Login screen</h1>, '/login'),
  page(<RequireAuth roles={['Admin', 'Librarian']}><h1>Staff area</h1></RequireAuth>, '/staff'),
];

describe('RequireAuth', () => {
  it('redirects anonymous users to the login page', async () => {
    renderWithProviders(routes, '/staff');
    expect(await screen.findByRole('heading', { name: 'Login screen' })).toBeInTheDocument();
  });

  it('shows 403 to a signed-in user without the role', async () => {
    signInAs('Member');
    renderWithProviders(routes, '/staff');
    expect(await screen.findByText('403: Not allowed')).toBeInTheDocument();
  });

  it('renders the page for an allowed role', async () => {
    signInAs('Librarian');
    renderWithProviders(routes, '/staff');
    expect(await screen.findByRole('heading', { name: 'Staff area' })).toBeInTheDocument();
  });
});

describe('RequireAuth after sign-out', () => {
  it('does not remember the previous page when the user signs out deliberately', async () => {
    signInAs('Librarian');
    const { router } = renderWithProviders(
      [
        page(<h1>Login screen</h1>, '/login'),
        page(<RequireAuth><SignOutButton /></RequireAuth>, '/staff'),
      ],
      '/staff',
    );

    (await screen.findByRole('button', { name: 'Sign out' })).click();

    expect(await screen.findByRole('heading', { name: 'Login screen' })).toBeInTheDocument();
    expect(router.state.location.state).toBeNull(); // no "from": the next login starts at the dashboard
  });
});

function SignOutButton() {
  const { logout } = useAuth();
  return <button onClick={logout}>Sign out</button>;
}
