import React, { useState } from 'react';
import {
  Alert, Box, Button, DialogActions, DialogContent, DialogTitle, FormControl, Grid, InputLabel, MenuItem, Paper,
  Select, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography,
} from '@mui/material';
import { DialogoResponsivo } from '../../../../components/common/DialogoResponsivo';
import { useFieldArray, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import {
  MSG_EDITAR_TELEFONE, TIPOS_TELEFONE, descricaoTipoTelefone, digitos, telefoneVazio, validarTelefone, type ITelefone,
} from '../telefonesContatos';

/** Diálogo "Telefone" — spec_entidade_telefones_contatos §3.1 e §6 (RT-D1). */
const TelefoneDialogo: React.FC<{
  inicial: ITelefone;
  linha: number;
  onConfirmar: (t: ITelefone) => void;
  onCancelar: () => void;
}> = ({ inicial, linha, onConfirmar, onCancelar }) => {
  const [t, setT] = useState<ITelefone>(inicial);
  const [erros, setErros] = useState<string[]>([]);

  const confirmar = () => {
    const e = validarTelefone(t, linha);
    setErros(e);
    if (e.length === 0) onConfirmar(t);
  };

  return (
    <DialogoResponsivo open onClose={onCancelar} maxWidth="sm" fullWidth>
      <DialogTitle>Telefone</DialogTitle>
      <DialogContent>
        {erros.length > 0 && (
          <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>{erros.join('\n')}</Alert>
        )}
        <Grid container spacing={2} sx={{ mt: 0.5 }}>
          <Grid size={{ xs: 12, sm: 6 }}>
            <FormControl fullWidth size="small" required>
              <InputLabel>Tipo</InputLabel>
              <Select label="Tipo" value={t.tipo ?? ''} onChange={(ev) => setT({ ...t, tipo: Number(ev.target.value) })}>
                {TIPOS_TELEFONE.map((x) => <MenuItem key={x.codigo} value={x.codigo}>{x.descricao}</MenuItem>)}
              </Select>
            </FormControl>
          </Grid>
          <Grid size={{ xs: 6, sm: 3 }}>
            <TextField label="DDD" size="small" fullWidth value={t.ddd} onChange={(ev) => setT({ ...t, ddd: digitos(ev.target.value, 3) })} />
          </Grid>
          <Grid size={{ xs: 6, sm: 3 }}>
            <TextField label="DDI" size="small" fullWidth value={t.ddi} onChange={(ev) => setT({ ...t, ddi: digitos(ev.target.value, 3) })} />
          </Grid>
          <Grid size={{ xs: 12, sm: 6 }}>
            <TextField
              label="Telefone" size="small" fullWidth value={t.telefone}
              onChange={(ev) => setT({ ...t, telefone: digitos(ev.target.value, 15) })}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 6 }}>
            <TextField
              label="Observação" size="small" fullWidth value={t.observacao} slotProps={{ htmlInput: { maxLength: 30 } }}
              onChange={(ev) => setT({ ...t, observacao: ev.target.value })}
            />
          </Grid>
        </Grid>
      </DialogContent>
      <DialogActions>
        <Button onClick={onCancelar}>Cancelar</Button>
        <Button variant="contained" onClick={confirmar}>Confirmar</Button>
      </DialogActions>
    </DialogoResponsivo>
  );
};

/** Aba Telefones da Entidade: grade + Incluir/Editar/Excluir (duplo clique edita) — spec_entidade_telefones_contatos §6. */
export const TelefonesGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const { control } = useFormContext<IEntidadeForm>();
  const { fields, append, update, remove } = useFieldArray({ control, name: 'telefones', keyName: 'key' });
  const [selecionado, setSelecionado] = useState<number | null>(null);
  const [edicao, setEdicao] = useState<{ indice: number | null; telefone: ITelefone } | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const linhas = fields as (ITelefone & { key: string })[];

  const editar = (indice: number | null) => {
    if (indice == null || !linhas[indice]) {
      setAviso(MSG_EDITAR_TELEFONE);
      return;
    }
    setAviso(null);
    const { key: _k, ...telefone } = linhas[indice];
    setEdicao({ indice, telefone });
  };

  const excluir = () => {
    if (selecionado == null || !linhas[selecionado]) return;
    remove(selecionado);
    setSelecionado(null);
  };

  const confirmar = (t: ITelefone) => {
    if (edicao?.indice == null) append(t);
    else update(edicao.indice, t);
    setEdicao(null);
  };

  return (
    <Box>
      <Stack direction="row" spacing={1} sx={{ mb: 1, alignItems: 'center' }}>
        <Typography variant="subtitle2" sx={{ flexGrow: 1 }}>Lista de Telefones</Typography>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => setEdicao({ indice: null, telefone: telefoneVazio() })}>Incluir</Button>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => editar(selecionado)}>Editar</Button>
        <Button size="small" variant="outlined" color="error" disabled={isBrowse || selecionado == null} onClick={excluir}>Excluir</Button>
      </Stack>
      {aviso && <Alert severity="warning" sx={{ mb: 1 }} onClose={() => setAviso(null)}>{aviso}</Alert>}
      <TableContainer component={Paper} variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              {['Tipo', 'DDD', 'DDI', 'Telefone', 'Observação'].map((h) => <TableCell key={h}>{h}</TableCell>)}
            </TableRow>
          </TableHead>
          <TableBody>
            {linhas.length === 0 && <TableRow><TableCell colSpan={5}>Nenhum telefone.</TableCell></TableRow>}
            {linhas.map((t, i) => (
              <TableRow
                key={t.key} hover selected={selecionado === i} sx={{ cursor: 'pointer' }}
                onClick={() => setSelecionado(i)} onDoubleClick={() => !isBrowse && editar(i)}
              >
                <TableCell>{descricaoTipoTelefone(t.tipo)}</TableCell>
                <TableCell>{t.ddd}</TableCell>
                <TableCell>{t.ddi}</TableCell>
                <TableCell>{t.telefone}</TableCell>
                <TableCell>{t.observacao}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>

      {edicao && (
        <TelefoneDialogo
          inicial={edicao.telefone}
          linha={(edicao.indice ?? linhas.length) + 1}
          onConfirmar={confirmar}
          onCancelar={() => setEdicao(null)}
        />
      )}
    </Box>
  );
};
