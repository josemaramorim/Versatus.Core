import React, { useState } from 'react';
import {
  Alert, Box, Button, DialogActions, DialogContent, DialogTitle, Grid, Paper, Stack, Table, TableBody, TableCell,
  TableContainer, TableHead, TableRow, TextField, Typography,
} from '@mui/material';
import { DialogoResponsivo } from '../../../../components/common/DialogoResponsivo';
import { useFieldArray, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { Lookup } from '../../../../components/common/Lookup';
import { CPFMask } from '../../../../components/common/TextMasks';
import { useParametroBool } from '../../../../hooks/useParametro';
import { deveLimparCpfCnpj } from '../cpfCnpj';
import {
  MSG_EDITAR_CONTATO, contatoVazio, digitos, formatarCpf, formatarData, validarContato, type IContato,
} from '../telefonesContatos';

/** Diálogo "Contato" — spec_entidade_telefones_contatos §3.2 e §6 (RT-D1). */
const ContatoDialogo: React.FC<{
  inicial: IContato;
  outros: IContato[];
  aceitaCpfInvalido: boolean;
  onConfirmar: (c: IContato) => void;
  onCancelar: () => void;
}> = ({ inicial, outros, aceitaCpfInvalido, onConfirmar, onCancelar }) => {
  const [c, setC] = useState<IContato>(inicial);
  const [erros, setErros] = useState<string[]>([]);

  // VAL-CO-03: CPF inválido com AceitaCnpjCpfInvalido ligado — pergunta ao sair do campo; "Não" limpa.
  const conferirCpf = () => {
    if (deveLimparCpfCnpj(c.cpf, aceitaCpfInvalido, (p) => window.confirm(p))) setC({ ...c, cpf: '' });
  };

  const confirmar = () => {
    const e = validarContato(c, outros, aceitaCpfInvalido, new Date());
    setErros(e);
    if (e.length === 0) onConfirmar({ ...c, nome: c.nome.trim() });
  };

  return (
    <DialogoResponsivo open onClose={onCancelar} maxWidth="md" fullWidth>
      <DialogTitle>Contato</DialogTitle>
      <DialogContent>
        {erros.length > 0 && (
          <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>{erros.join('\n')}</Alert>
        )}
        <Grid container spacing={2} sx={{ mt: 0.5 }}>
          <Grid size={{ xs: 12, sm: 4 }}>
            <Lookup
              tipo="tipoContato" label="Tipo" required value={c.idTipoContato}
              onChange={(id, item) => setC({ ...c, idTipoContato: id, tipoContato: item?.descricao ?? '' })}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 8 }}>
            <TextField
              label="Nome" size="small" fullWidth required value={c.nome} slotProps={{ htmlInput: { maxLength: 50 } }}
              onChange={(ev) => setC({ ...c, nome: ev.target.value })}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <TextField
              label="CPF" size="small" fullWidth value={c.cpf} onBlur={conferirCpf}
              onChange={(ev) => setC({ ...c, cpf: ev.target.value })}
              slotProps={{ input: { inputComponent: CPFMask as any } }}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <TextField
              label="RG" size="small" fullWidth value={c.rg} slotProps={{ htmlInput: { maxLength: 15 } }}
              onChange={(ev) => setC({ ...c, rg: ev.target.value })}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 4 }}>
            <TextField
              label="Nascimento" type="date" size="small" fullWidth value={c.dataNascimento}
              slotProps={{ inputLabel: { shrink: true } }}
              onChange={(ev) => setC({ ...c, dataNascimento: ev.target.value })}
            />
          </Grid>
          <Grid size={{ xs: 4, sm: 2 }}>
            <TextField label="DDI" size="small" fullWidth value={c.ddi} onChange={(ev) => setC({ ...c, ddi: digitos(ev.target.value, 3) })} />
          </Grid>
          <Grid size={{ xs: 4, sm: 2 }}>
            <TextField label="DDD" size="small" fullWidth value={c.ddd} onChange={(ev) => setC({ ...c, ddd: digitos(ev.target.value, 3) })} />
          </Grid>
          <Grid size={{ xs: 4, sm: 3 }}>
            <TextField
              label="Telefone" size="small" fullWidth value={c.telefone}
              onChange={(ev) => setC({ ...c, telefone: digitos(ev.target.value, 15) })}
            />
          </Grid>
          <Grid size={{ xs: 12, sm: 5 }}>
            <TextField
              label="E-mail" size="small" fullWidth value={c.email} slotProps={{ htmlInput: { maxLength: 50 } }}
              onChange={(ev) => setC({ ...c, email: ev.target.value })}
            />
          </Grid>
          <Grid size={12}>
            <TextField
              label="Observação" size="small" fullWidth multiline minRows={3} value={c.observacao}
              onChange={(ev) => setC({ ...c, observacao: ev.target.value })}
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

/** Aba Contatos da Entidade: grade + Incluir/Editar/Excluir (duplo clique edita) — spec_entidade_telefones_contatos §6. */
export const ContatosGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const { control } = useFormContext<IEntidadeForm>();
  const { fields, append, update, remove } = useFieldArray({ control, name: 'contatos', keyName: 'key' });
  const aceitaCpfInvalido = useParametroBool('ACEITACNPJCPFINVALIDO');
  const [selecionado, setSelecionado] = useState<number | null>(null);
  const [edicao, setEdicao] = useState<{ indice: number | null; contato: IContato } | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const linhas = fields as (IContato & { key: string })[];

  const editar = (indice: number | null) => {
    if (indice == null || !linhas[indice]) {
      setAviso(MSG_EDITAR_CONTATO);
      return;
    }
    setAviso(null);
    const { key: _k, ...contato } = linhas[indice];
    setEdicao({ indice, contato });
  };

  const excluir = () => {
    if (selecionado == null || !linhas[selecionado]) return;
    remove(selecionado);
    setSelecionado(null);
  };

  const confirmar = (c: IContato) => {
    if (edicao?.indice == null) append(c);
    else update(edicao.indice, c);
    setEdicao(null);
  };

  return (
    <Box>
      <Stack direction="row" spacing={1} sx={{ mb: 1, alignItems: 'center' }}>
        <Typography variant="subtitle2" sx={{ flexGrow: 1 }}>Lista de Contatos</Typography>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => setEdicao({ indice: null, contato: contatoVazio() })}>Incluir</Button>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => editar(selecionado)}>Editar</Button>
        <Button size="small" variant="outlined" color="error" disabled={isBrowse || selecionado == null} onClick={excluir}>Excluir</Button>
      </Stack>
      {aviso && <Alert severity="warning" sx={{ mb: 1 }} onClose={() => setAviso(null)}>{aviso}</Alert>}
      <TableContainer component={Paper} variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              {['Tipo', 'Nome', 'CPF', 'RG', 'Nascimento', 'DDI', 'DDD', 'Telefone', 'E-mail'].map((h) => <TableCell key={h}>{h}</TableCell>)}
            </TableRow>
          </TableHead>
          <TableBody>
            {linhas.length === 0 && <TableRow><TableCell colSpan={9}>Nenhum contato.</TableCell></TableRow>}
            {linhas.map((c, i) => (
              <TableRow
                key={c.key} hover selected={selecionado === i} sx={{ cursor: 'pointer' }}
                onClick={() => setSelecionado(i)} onDoubleClick={() => !isBrowse && editar(i)}
              >
                <TableCell>{c.tipoContato}</TableCell>
                <TableCell>{c.nome}</TableCell>
                <TableCell>{formatarCpf(c.cpf)}</TableCell>
                <TableCell>{c.rg}</TableCell>
                <TableCell>{formatarData(c.dataNascimento)}</TableCell>
                <TableCell>{c.ddi}</TableCell>
                <TableCell>{c.ddd}</TableCell>
                <TableCell>{c.telefone}</TableCell>
                <TableCell>{c.email}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>

      {edicao && (
        <ContatoDialogo
          inicial={edicao.contato}
          outros={linhas.filter((_, i) => i !== edicao.indice)}
          aceitaCpfInvalido={aceitaCpfInvalido}
          onConfirmar={confirmar}
          onCancelar={() => setEdicao(null)}
        />
      )}
    </Box>
  );
};
