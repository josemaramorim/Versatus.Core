import React, { useState } from 'react';
import {
  AppBar,
  Toolbar,
  Typography,
  Box,
  IconButton,
  Avatar,
  Tooltip,
  Menu,
  MenuItem,
  ListItemIcon,
  ListItemText,
  alpha
} from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import NotificationsNoneIcon from '@mui/icons-material/NotificationsNone';
import MenuIcon from '@mui/icons-material/Menu';
import MoreVertIcon from '@mui/icons-material/MoreVert';
import { Sun, Moon } from 'lucide-react';
import { ModuleSelectorButton } from './ModuleSelectorButton';
import { FavoritesSelectorButton } from './FavoritesSelectorButton';
import { useThemeMode } from '../../context/ThemeContext';
import { useResponsivo } from '../../hooks/useResponsivo';

interface TopBarProps {
  /** FR-02: abre o menu temporário (abaixo de md). */
  onAbrirMenu?: () => void;
}

export const TopBar: React.FC<TopBarProps> = ({ onAbrirMenu }) => {
  const { mode, toggleTheme } = useThemeMode();
  const { modoMenu, estreita } = useResponsivo();
  // FR-05: abaixo de sm, tema, busca e notificações ficam no menu "⋮".
  const [ancoraMais, setAncoraMais] = useState<HTMLElement | null>(null);

  return (
    <AppBar
      position="sticky"
      color="inherit"
      elevation={0}
      sx={{
        top: 0,
        zIndex: (theme) => theme.zIndex.drawer + 1,
        backdropFilter: 'blur(6px)',
        bgcolor: (theme) => alpha(theme.palette.background.paper, 0.85),
        borderBottom: '1px solid',
        borderColor: 'divider'
      }}
    >
      <Toolbar variant="dense" sx={{ height: 64, px: { xs: 1, sm: 3 }, gap: { xs: 0.5, sm: 0 } }}>
        {modoMenu === 'temporario' && (
          <IconButton aria-label="Abrir menu" edge="start" onClick={onAbrirMenu} sx={{ mr: { xs: 0, sm: 1 } }}>
            <MenuIcon />
          </IconButton>
        )}
        <Typography
          variant="h6"
          component="div"
          sx={{
            mr: { xs: 1, sm: 2.5 },
            fontSize: { xs: '1rem', sm: '1.25rem' },
            fontWeight: 800,
            letterSpacing: '-0.5px',
            color: 'primary.main',
            display: 'flex',
            alignItems: 'center',
            gap: 1,
            flexShrink: 0
          }}
        >
          VERSATUS{' '}
          {!estreita && (
            <Typography
              component="span"
              variant="caption"
              sx={{ bgcolor: 'primary.main', color: '#fff', px: 0.8, py: 0.2, borderRadius: 1, fontWeight: 700 }}
            >
              ERP
            </Typography>
          )}
        </Typography>

        {/* Botões seletores de Módulo e Favoritos */}
        <Box sx={{ display: 'flex', alignItems: 'center', gap: { xs: 0.75, sm: 1.5 }, minWidth: 0 }}>
          <ModuleSelectorButton />
          <FavoritesSelectorButton />
        </Box>

        <Box sx={{ flexGrow: 1 }} />

        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, flexShrink: 0 }}>
          {estreita ? (
            <>
              <IconButton size="small" aria-label="Mais opções" onClick={(e) => setAncoraMais(e.currentTarget)} sx={{ color: 'text.secondary' }}>
                <MoreVertIcon />
              </IconButton>
              <Menu anchorEl={ancoraMais} open={Boolean(ancoraMais)} onClose={() => setAncoraMais(null)}>
                <MenuItem
                  onClick={() => {
                    toggleTheme();
                    setAncoraMais(null);
                  }}
                >
                  <ListItemIcon>{mode === 'dark' ? <Sun size={20} /> : <Moon size={20} />}</ListItemIcon>
                  <ListItemText>{mode === 'dark' ? 'Tema claro' : 'Tema escuro'}</ListItemText>
                </MenuItem>
                <MenuItem onClick={() => setAncoraMais(null)}>
                  <ListItemIcon><SearchIcon fontSize="small" /></ListItemIcon>
                  <ListItemText>Busca (em breve)</ListItemText>
                </MenuItem>
                <MenuItem onClick={() => setAncoraMais(null)}>
                  <ListItemIcon><NotificationsNoneIcon fontSize="small" /></ListItemIcon>
                  <ListItemText>Notificações</ListItemText>
                </MenuItem>
              </Menu>
            </>
          ) : (
          <>
          {/* Seletor discreto de Tema Claro / Escuro (IconButton puro com Sol/Lua) */}
          <Tooltip title={mode === 'dark' ? 'Alternar para tema claro' : 'Alternar para tema escuro'}>
            <IconButton
              size="small"
              onClick={toggleTheme}
              sx={{
                color: mode === 'dark' ? 'warning.light' : 'text.secondary',
                transition: 'transform 0.2s ease',
                '&:hover': { transform: 'scale(1.1)' }
              }}
            >
              {mode === 'dark' ? <Sun size={20} /> : <Moon size={20} />}
            </IconButton>
          </Tooltip>

          <Tooltip title="Busca (⌘K — Em breve)">
            <IconButton size="small" sx={{ color: 'text.secondary' }}>
              <SearchIcon />
            </IconButton>
          </Tooltip>

          <Tooltip title="Notificações">
            <IconButton size="small" sx={{ color: 'text.secondary' }}>
              <NotificationsNoneIcon />
            </IconButton>
          </Tooltip>
          </>
          )}

          <Avatar
            alt="Usuário Demonstrador"
            sx={{
              width: 34,
              height: 34,
              ml: { xs: 0, sm: 1 },
              bgcolor: 'primary.main',
              fontSize: 14,
              fontWeight: 700,
              cursor: 'pointer'
            }}
          >
            US
          </Avatar>
        </Box>
      </Toolbar>
    </AppBar>
  );
};
