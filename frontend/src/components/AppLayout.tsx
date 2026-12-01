import { useState, type ReactNode } from 'react';
import { NavLink, Outlet } from 'react-router';
import {
  AppBar, Box, Chip, Divider, Drawer, IconButton, List, ListItemButton, ListItemIcon, ListItemText,
  ListSubheader, Toolbar, Tooltip, Typography, useMediaQuery, useTheme,
} from '@mui/material';
import MenuIcon from '@mui/icons-material/Menu';
import DashboardIcon from '@mui/icons-material/SpaceDashboardOutlined';
import MenuBookIcon from '@mui/icons-material/MenuBookOutlined';
import BookmarksIcon from '@mui/icons-material/BookmarksOutlined';
import InventoryIcon from '@mui/icons-material/Inventory2Outlined';
import LabelIcon from '@mui/icons-material/LabelOutlined';
import DeskIcon from '@mui/icons-material/PointOfSaleOutlined';
import HistoryIcon from '@mui/icons-material/HistoryOutlined';
import PeopleIcon from '@mui/icons-material/PeopleOutline';
import LogoutIcon from '@mui/icons-material/Logout';
import type { Role } from '@/api/types';
import { useAuth } from '@/auth/AuthContext';

const DRAWER_WIDTH = 248;

interface NavItem {
  to: string;
  label: string;
  icon: ReactNode;
  roles?: Role[];
}

/** Navigation is built from the user's role (role-based navigation). The API still enforces access. */
const sections: { title: string; items: NavItem[] }[] = [
  {
    title: 'Library',
    items: [
      { to: '/', label: 'Dashboard', icon: <DashboardIcon /> },
      { to: '/catalog', label: 'Catalog', icon: <MenuBookIcon /> },
      { to: '/my-loans', label: 'My loans', icon: <BookmarksIcon />, roles: ['Member'] },
    ],
  },
  {
    title: 'Staff',
    items: [
      { to: '/circulation', label: 'Circulation desk', icon: <DeskIcon />, roles: ['Admin', 'Librarian'] },
      { to: '/history', label: 'Transaction history', icon: <HistoryIcon />, roles: ['Admin', 'Librarian'] },
      { to: '/inventory', label: 'Inventory', icon: <InventoryIcon />, roles: ['Admin', 'Librarian'] },
      { to: '/reference-data', label: 'Authors & categories', icon: <LabelIcon />, roles: ['Admin', 'Librarian'] },
      { to: '/users', label: 'Users', icon: <PeopleIcon />, roles: ['Admin'] },
    ],
  },
];

export function AppLayout() {
  const { user, hasRole, logout } = useAuth();
  const theme = useTheme();
  const isDesktop = useMediaQuery(theme.breakpoints.up('md'));
  const [mobileOpen, setMobileOpen] = useState(false);

  const visibleSections = sections
    .map((s) => ({ ...s, items: s.items.filter((i) => !i.roles || hasRole(...i.roles)) }))
    .filter((s) => s.items.length > 0);

  const drawer = (
    <Box component="nav" aria-label="Main navigation" onClick={() => setMobileOpen(false)}>
      <Toolbar>
        <Typography variant="h6" noWrap sx={{ fontWeight: 700 }}>📚 Library</Typography>
      </Toolbar>
      <Divider />
      {visibleSections.map((section) => (
        <List key={section.title} subheader={<ListSubheader>{section.title}</ListSubheader>} dense>
          {section.items.map((item) => (
            <ListItemButton
              key={item.to}
              component={NavLink}
              to={item.to}
              end={item.to === '/'}
              sx={{ mx: 1, borderRadius: 2, '&.active': { bgcolor: 'action.selected', fontWeight: 600 } }}
            >
              <ListItemIcon>{item.icon}</ListItemIcon>
              <ListItemText primary={item.label} />
            </ListItemButton>
          ))}
        </List>
      ))}
    </Box>
  );

  return (
    <Box sx={{ display: 'flex', minHeight: '100vh' }}>
      <AppBar position="fixed" color="inherit" elevation={0} sx={{ zIndex: (t) => t.zIndex.drawer + 1, borderBottom: 1, borderColor: 'divider' }}>
        <Toolbar>
          {!isDesktop && (
            <IconButton edge="start" aria-label="Open navigation" onClick={() => setMobileOpen(true)} sx={{ mr: 1 }}>
              <MenuIcon />
            </IconButton>
          )}
          <Typography variant="h6" sx={{ flexGrow: 1 }} noWrap>Library Management System</Typography>
          {user && (
            <>
              <Box sx={{ display: { xs: 'none', sm: 'flex' }, alignItems: 'center', gap: 1, mr: 1 }}>
                <Typography variant="body2">{user.fullName}</Typography>
                <Chip size="small" label={user.role} color={user.role === 'Member' ? 'default' : 'primary'} />
              </Box>
              <Tooltip title="Sign out">
                {/* The route guard redirects to /login once the session is gone (see RequireAuth / signedOut). */}
                <IconButton aria-label="Sign out" onClick={logout}>
                  <LogoutIcon />
                </IconButton>
              </Tooltip>
            </>
          )}
        </Toolbar>
      </AppBar>

      <Drawer
        variant={isDesktop ? 'permanent' : 'temporary'}
        open={isDesktop || mobileOpen}
        onClose={() => setMobileOpen(false)}
        ModalProps={{ keepMounted: true }}
        sx={{ width: DRAWER_WIDTH, flexShrink: 0, '& .MuiDrawer-paper': { width: DRAWER_WIDTH, boxSizing: 'border-box' } }}
      >
        {drawer}
      </Drawer>

      <Box component="main" sx={{ flexGrow: 1, p: { xs: 2, md: 3 }, minWidth: 0 }}>
        <Toolbar />
        <Outlet />
      </Box>
    </Box>
  );
}
