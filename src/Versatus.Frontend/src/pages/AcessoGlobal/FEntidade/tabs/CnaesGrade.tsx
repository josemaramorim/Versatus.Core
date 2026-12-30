import React, { useState } from 'react';
import {
  Alert, Box, Button, Checkbox, DialogActions, DialogContent, DialogTitle, FormControlLabel, Grid, Paper, Stack, Table,
  TableBody, TableCell, TableContainer, TableHead, TableRow, Typography,
} from '@mui/material';
import { DialogoResponsivo } from '../../../../components/common/DialogoResponsivo';
import { useFieldArray, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { Lookup } from '../../../../components/common/Lookup';
import {
  MSG_EDITAR_CNAE, aoExcluirCnae, aoIncluirCnae, cnaeVazio, validarCnae, validarListaCnaes, type ICnaeEntidade,
} from '../cnaesEmpresas';

/** Diálogo "CNAE" — spec_entidade_cnaes_empresas §6 (ED-D1). */
const CnaeDialogo: React.FC<{
  inicial: ICnaeEntidade;
  outros: ICnaeEntidade[];
  onConfirmar: (c: ICnaeEntidade) => void;
  onCancelar: () => void;
}> = ({ inicial, outros, onConfirmar, onCancelar }) => {
  const [c, setC] = useState<ICnaeEntidade>(inicial);
  const [erros, setErros] = useState<string[]>([]);

  const confirmar = () => {
    const e = validarCnae(c, outros);
    setErros(e);
    if (e.length === 0) onConfirmar(c);
  };

  return (
    <DialogoResponsivo open onClose={onCancelar} maxWidth="sm" fullWidth>
      <DialogTitle>CNAE</DialogTitle>
      <DialogContent>
        {erros.length > 0 && <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>{erros.join('\n')}</Alert>}
        <Grid container spacing={2} sx={{ mt: 0.5 }}>
          <Grid size={12}>
            <Lookup
              tipo="cnae" label="CNAE" required value={c.idCnae}
              onChange={(id, item) => setC({ ...c, idCnae: id, cnae: item?.descricao ?? '' })}
            />
          </Grid>
          <Grid size={12}>
            <FormControlLabel
              control={<Checkbox checked={c.principal} onChange={(ev) => setC({ ...c, principal: ev.target.checked })} />}
              label="Principal"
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

/** Aba CNAE da Entidade jurídica: grade + Incluir/Editar/Excluir — spec_entidade_cnaes_empresas §6. */
export const CnaesGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const { control } = useFormContext<IEntidadeForm>();
  const { fields, update, replace } = useFieldArray({ control, name: 'cnaes', keyName: 'key' });
  const [selecionado, setSelecionado] = useState<number | null>(null);
  const [edicao, setEdicao] = useState<{ indice: number | null; cnae: ICnaeEntidade } | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const linhas = fields as (ICnaeEntidade & { key: string })[];
  const semChave = (): ICnaeEntidade[] => linhas.map(({ key: _k, ...c }) => c);
  const problemaLista = validarListaCnaes(semChave());

  const editar = (indice: number | null) => {
    if (indice == null || !linhas[indice]) {
      setAviso(MSG_EDITAR_CNAE);
      return;
    }
    setAviso(null);
    const { key: _k, ...cnae } = linhas[indice];
    setEdicao({ indice, cnae });
  };

  const excluir = () => {
    if (selecionado == null || !linhas[selecionado]) return;
    replace(aoExcluirCnae(semChave(), selecionado)); // OP-CN-02
    setSelecionado(null);
  };

  const confirmar = (c: ICnaeEntidade) => {
    if (edicao?.indice == null) replace(aoIncluirCnae(semChave(), c)); // OP-CN-01
    else update(edicao.indice, c);
    setEdicao(null);
  };

  return (
    <Box>
      <Stack direction="row" spacing={1} sx={{ mb: 1, alignItems: 'center', flexWrap: 'wrap' }}>
        <Typography variant="subtitle2" sx={{ flexGrow: 1 }}>Lista de CNAEs</Typography>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => setEdicao({ indice: null, cnae: cnaeVazio() })}>Incluir</Button>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => editar(selecionado)}>Editar</Button>
        <Button size="small" variant="outlined" color="error" disabled={isBrowse || selecionado == null} onClick={excluir}>Excluir</Button>
      </Stack>
      {aviso && <Alert severity="warning" sx={{ mb: 1 }} onClose={() => setAviso(null)}>{aviso}</Alert>}
      {problemaLista && <Alert severity="warning" sx={{ mb: 1 }}>{problemaLista}</Alert>}
      <TableContainer component={Paper} variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>CNAE</TableCell>
              <TableCell>Principal</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {linhas.length === 0 && <TableRow><TableCell colSpan={2}>Nenhum CNAE.</TableCell></TableRow>}
            {linhas.map((c, i) => (
              <TableRow
                key={c.key} hover selected={selecionado === i} sx={{ cursor: 'pointer' }}
                onClick={() => setSelecionado(i)} onDoubleClick={() => !isBrowse && editar(i)}
              >
                <TableCell>{c.cnae}</TableCell>
                <TableCell>{c.principal ? 'Sim' : 'Não'}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>

      {edicao && (
        <CnaeDialogo
          inicial={edicao.cnae}
          outros={linhas.filter((_, i) => i !== edicao.indice)}
          onConfirmar={confirmar}
          onCancelar={() => setEdicao(null)}
        />
      )}
    </Box>
  );
};
