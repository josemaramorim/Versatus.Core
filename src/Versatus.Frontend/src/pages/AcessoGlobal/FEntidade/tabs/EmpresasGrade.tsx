import React, { useState } from 'react';
import {
  Alert, Box, Button, Checkbox, DialogActions, DialogContent, DialogTitle, FormControlLabel, Grid, Paper, Stack, Table,
  TableBody, TableCell, TableContainer, TableHead, TableRow, Typography,
} from '@mui/material';
import { DialogoResponsivo } from '../../../../components/common/DialogoResponsivo';
import { useFieldArray, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { Lookup } from '../../../../components/common/Lookup';
import { useParametroBool } from '../../../../hooks/useParametro';
import { MSG_EDITAR_EMPRESA, empresaVazia, validarEmpresa, type IEmpresaVinculada } from '../cnaesEmpresas';

/** Diálogo "Empresa" — spec_entidade_cnaes_empresas §6 (ED-D1). Empresa vem do login: Lookup sem Info. */
const EmpresaDialogo: React.FC<{
  inicial: IEmpresaVinculada;
  original: IEmpresaVinculada | null;
  outras: IEmpresaVinculada[];
  onConfirmar: (e: IEmpresaVinculada) => void;
  onCancelar: () => void;
}> = ({ inicial, original, outras, onConfirmar, onCancelar }) => {
  const [e, setE] = useState<IEmpresaVinculada>(inicial);
  const [erros, setErros] = useState<string[]>([]);

  const confirmar = () => {
    const r = validarEmpresa(e, outras, original);
    setErros(r);
    if (r.length === 0) onConfirmar(e);
  };

  return (
    <DialogoResponsivo open onClose={onCancelar} maxWidth="sm" fullWidth>
      <DialogTitle>Empresa vinculada</DialogTitle>
      <DialogContent>
        {erros.length > 0 && <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>{erros.join('\n')}</Alert>}
        <Grid container spacing={2} sx={{ mt: 0.5 }}>
          <Grid size={12}>
            <Lookup
              tipo="empresa" label="Empresa" required value={e.idEmpresa} disabled={!!original?.gravada}
              onChange={(id, item) => setE({ ...e, idEmpresa: id, empresa: item?.descricao ?? '' })}
            />
          </Grid>
          <Grid size={12}>
            <FormControlLabel
              control={<Checkbox checked={e.ativo} onChange={(ev) => setE({ ...e, ativo: ev.target.checked })} />}
              label="Ativo"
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

/**
 * Aba Empresas vinculadas: só com a entidade gravada (UI-EE-01). Com DisponibilizaEntidadeEmpresa (PAR-18) ligado a
 * grade fica só para leitura e o servidor mantém os vínculos (UI-EE-02).
 */
export const EmpresasGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const { control, watch } = useFormContext<IEntidadeForm>();
  const { fields, append, update, remove } = useFieldArray({ control, name: 'empresas', keyName: 'key' });
  const travada = useParametroBool('DISPONIBILIZAENTIDADEEMPRESA');
  const gravada = Number(watch('idEntidade') || 0) > 0;
  const [selecionado, setSelecionado] = useState<number | null>(null);
  const [edicao, setEdicao] = useState<{ indice: number | null; empresa: IEmpresaVinculada } | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const linhas = fields as (IEmpresaVinculada & { key: string })[];
  const bloqueado = isBrowse || travada;

  if (!gravada) {
    return <Alert severity="info">As empresas vinculadas ficam disponíveis depois que a entidade for gravada.</Alert>;
  }

  const editar = (indice: number | null) => {
    if (indice == null || !linhas[indice]) {
      setAviso(MSG_EDITAR_EMPRESA);
      return;
    }
    setAviso(null);
    const { key: _k, ...empresa } = linhas[indice];
    setEdicao({ indice, empresa });
  };

  const excluir = () => {
    if (selecionado == null || !linhas[selecionado]) return;
    remove(selecionado); // VAL-EE-06 (permissão do perfil) é conferida no servidor ao gravar (ED-D4)
    setSelecionado(null);
  };

  const confirmar = (e: IEmpresaVinculada) => {
    if (edicao?.indice == null) append(e);
    else update(edicao.indice, e);
    setEdicao(null);
  };

  const original = edicao?.indice == null ? null : (() => {
    const { key: _k, ...e } = linhas[edicao.indice];
    return e;
  })();

  return (
    <Box>
      <Stack direction="row" spacing={1} sx={{ mb: 1, alignItems: 'center', flexWrap: 'wrap' }}>
        <Typography variant="subtitle2" sx={{ flexGrow: 1 }}>Empresas vinculadas</Typography>
        <Button size="small" variant="outlined" disabled={bloqueado} onClick={() => setEdicao({ indice: null, empresa: empresaVazia() })}>Incluir</Button>
        <Button size="small" variant="outlined" disabled={bloqueado} onClick={() => editar(selecionado)}>Editar</Button>
        <Button size="small" variant="outlined" color="error" disabled={bloqueado || selecionado == null} onClick={excluir}>Excluir</Button>
      </Stack>
      {travada && (
        <Alert severity="info" sx={{ mb: 1 }}>
          O parâmetro DisponibilizaEntidadeEmpresa está ligado: os vínculos com as empresas são mantidos pelo sistema.
        </Alert>
      )}
      {aviso && <Alert severity="warning" sx={{ mb: 1 }} onClose={() => setAviso(null)}>{aviso}</Alert>}
      <TableContainer component={Paper} variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              <TableCell>Empresa</TableCell>
              <TableCell>Ativo</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {linhas.length === 0 && <TableRow><TableCell colSpan={2}>Nenhuma empresa.</TableCell></TableRow>}
            {linhas.map((e, i) => (
              <TableRow
                key={e.key} hover selected={selecionado === i} sx={{ cursor: 'pointer' }}
                onClick={() => setSelecionado(i)} onDoubleClick={() => !bloqueado && editar(i)}
              >
                <TableCell>{e.empresa}</TableCell>
                <TableCell>{e.ativo ? 'Sim' : 'Não'}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>

      {edicao && (
        <EmpresaDialogo
          inicial={edicao.empresa}
          original={original}
          outras={linhas.filter((_, i) => i !== edicao.indice)}
          onConfirmar={confirmar}
          onCancelar={() => setEdicao(null)}
        />
      )}
    </Box>
  );
};
