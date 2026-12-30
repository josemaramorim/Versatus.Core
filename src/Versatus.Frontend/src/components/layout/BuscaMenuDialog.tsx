import React, { useEffect, useMemo, useRef, useState } from 'react';
import {
  Box,
  DialogContent,
  InputAdornment,
  List,
  ListItemButton,
  ListItemText,
  TextField,
  Typography,
} from '@mui/material';
import SearchIcon from '@mui/icons-material/Search';
import { DialogoResponsivo } from '../common/DialogoResponsivo';
import { useMenu } from '../../context/MenuContext';
import { useTabs } from '../../context/TabsContext';
import { achatarMenu, buscarNoMenu, favoritosComoItens } from '../../hooks/buscaMenu';
import type { ItemBuscaMenu } from '../../hooks/buscaMenu';

// Busca de rotinas no menu — docs/spec_busca_menu.md (BM-02, BM-07..BM-10).

interface BuscaMenuDialogProps {
  aberto: boolean;
  onFechar: () => void;
}

export const BuscaMenuDialog: React.FC<BuscaMenuDialogProps> = ({ aberto, onFechar }) => {
  const { modulos, favoritos, setModuloAtivo, isLoading } = useMenu();
  const { abrirAba } = useTabs();
  const [texto, setTexto] = useState('');
  const [selecionado, setSelecionado] = useState(0);
  const listaRef = useRef<HTMLUListElement>(null);

  const itens = useMemo(() => achatarMenu(modulos), [modulos]);
  const semTexto = texto.trim() === '';
  const resultados = useMemo(
    () => (semTexto ? favoritosComoItens(favoritos, modulos) : buscarNoMenu(itens, texto)),
    [semTexto, favoritos, modulos, itens, texto],
  );

  useEffect(() => {
    if (aberto) {
      setTexto('');
      setSelecionado(0);
    }
  }, [aberto]);

  useEffect(() => setSelecionado(0), [texto]);

  useEffect(() => {
    listaRef.current?.querySelector<HTMLElement>(`[data-indice="${selecionado}"]`)?.scrollIntoView({ block: 'nearest' });
  }, [selecionado]);

  const abrir = (item: ItemBuscaMenu) => {
    const modulo = modulos.find((m) => m.idModulo === item.idModulo);
    if (modulo) setModuloAtivo(modulo);
    abrirAba({ titulo: item.nome, rota: item.rota });
    onFechar();
  };

  const aoTeclar = (e: React.KeyboardEvent) => {
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      setSelecionado((s) => Math.min(s + 1, resultados.length - 1));
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setSelecionado((s) => Math.max(s - 1, 0));
    } else if (e.key === 'Enter' && resultados[selecionado]) {
      e.preventDefault();
      abrir(resultados[selecionado]);
    }
  };

  let aviso: string | null = null;
  if (isLoading) aviso = 'Carregando menu…';
  else if (semTexto && resultados.length === 0) aviso = 'Digite parte do nome da rotina';
  else if (!semTexto && resultados.length === 0) aviso = `Nenhuma rotina encontrada para "${texto.trim()}".`;

  return (
    <DialogoResponsivo
      open={aberto}
      onClose={onFechar}
      fullWidth
      maxWidth="sm"
      slotProps={{ paper: { sx: { alignSelf: { sm: 'flex-start' }, mt: { sm: 10 } } } }}
    >
      <Box sx={{ p: 2, pb: 1 }}>
        <TextField
          autoFocus
          fullWidth
          size="small"
          placeholder="Buscar rotina"
          value={texto}
          onChange={(e) => setTexto(e.target.value)}
          onKeyDown={aoTeclar}
          slotProps={{
            htmlInput: { 'aria-label': 'Buscar rotina' },
            input: {
              startAdornment: (
                <InputAdornment position="start">
                  <SearchIcon fontSize="small" />
                </InputAdornment>
              ),
            },
          }}
        />
      </Box>
      <DialogContent sx={{ pt: 0, px: 1, minHeight: 120, maxHeight: { sm: 420 } }}>
        {!isLoading && semTexto && resultados.length > 0 && (
          <Typography variant="caption" sx={{ px: 1.5, color: 'text.secondary' }}>
            Favoritos
          </Typography>
        )}
        {aviso ? (
          <Typography variant="body2" sx={{ p: 2, color: 'text.secondary', textAlign: 'center' }}>
            {aviso}
          </Typography>
        ) : (
          <List dense ref={listaRef} role="listbox">
            {resultados.map((item, i) => (
              <ListItemButton
                key={`${item.idRotina}|${item.caminho}`}
                data-indice={i}
                selected={i === selecionado}
                onMouseEnter={() => setSelecionado(i)}
                onClick={() => abrir(item)}
                sx={{ borderRadius: 1 }}
              >
                <ListItemText
                  primary={item.nome}
                  secondary={item.caminho}
                  slotProps={{ secondary: { sx: { color: item.corHex ?? 'text.secondary' } } }}
                />
              </ListItemButton>
            ))}
          </List>
        )}
      </DialogContent>
    </DialogoResponsivo>
  );
};
