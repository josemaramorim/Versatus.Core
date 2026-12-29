import React, { useState } from 'react';
import {
  Alert, Box, Button, Checkbox, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography,
} from '@mui/material';
import { useFieldArray, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import { useParametro } from '../../../../hooks/useParametro';
import { EnderecoDialogo } from './EnderecoDialogo';
import {
  MSG_EDITAR_SEM_SELECAO, aplicarSugestao, descricaoTipo, enderecoVazio, formatarCep, type IEndereco,
} from '../enderecos';

/** Aba Endereço da Entidade: grade + Incluir/Editar/Excluir (duplo clique edita) — spec_entidade_enderecos §6. */
export const EnderecosGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const { control } = useFormContext<IEntidadeForm>();
  const { fields, append, update, remove } = useFieldArray({ control, name: 'enderecos', keyName: 'key' });
  const parametroBairro = useParametro('AcaoBairroEntidade');
  const [selecionado, setSelecionado] = useState<number | null>(null);
  const [edicao, setEdicao] = useState<{ indice: number | null; endereco: IEndereco } | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);

  const incluir = async () => {
    // OP-EN-01: o servidor aplica SugerirCepFilialEnderecoEntidade
    const r = await fetch(buildApiEndpoint('/api/Entidade/endereco/novo'), { headers: getApiHeaders() }).catch(() => null);
    const novo = r?.ok ? aplicarSugestao(enderecoVazio(), await r.json()) : enderecoVazio();
    setEdicao({ indice: null, endereco: novo });
  };

  const editar = (indice: number | null) => {
    if (indice == null || !fields[indice]) {
      setAviso(MSG_EDITAR_SEM_SELECAO); // VAL-EN-15
      return;
    }
    setAviso(null);
    const { key: _k, ...endereco } = fields[indice] as IEndereco & { key: string };
    setEdicao({ indice, endereco });
  };

  const excluir = () => {
    if (selecionado == null || !fields[selecionado]) return;
    remove(selecionado); // a exclusão de verdade (VAL-EN-14) é conferida pelo servidor ao gravar
    setSelecionado(null);
  };

  const confirmar = (e: IEndereco) => {
    if (edicao?.indice == null) append(e);
    else update(edicao.indice, e);
    setEdicao(null);
  };

  return (
    <Box>
      <Stack direction="row" spacing={1} sx={{ mb: 1, alignItems: 'center' }}>
        <Typography variant="subtitle2" sx={{ flexGrow: 1 }}>Lista de Endereços</Typography>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => void incluir()}>Incluir</Button>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => editar(selecionado)}>Editar</Button>
        <Button size="small" variant="outlined" color="error" disabled={isBrowse || selecionado == null} onClick={excluir}>Excluir</Button>
      </Stack>
      {aviso && <Alert severity="warning" sx={{ mb: 1 }} onClose={() => setAviso(null)}>{aviso}</Alert>}
      <TableContainer component={Paper} variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>
              {['A', 'Endereço', 'CEP', 'Tipo', 'Logradouro', 'Número', 'Complemento', 'Cx. postal', 'Bairro', 'Cidade', 'Estado'].map((h) => (
                <TableCell key={h}>{h}</TableCell>
              ))}
            </TableRow>
          </TableHead>
          <TableBody>
            {fields.length === 0 && (
              <TableRow><TableCell colSpan={11}>Nenhum endereço.</TableCell></TableRow>
            )}
            {(fields as (IEndereco & { key: string })[]).map((e, i) => (
              <TableRow
                key={e.key} hover selected={selecionado === i} sx={{ cursor: 'pointer' }}
                onClick={() => setSelecionado(i)} onDoubleClick={() => !isBrowse && editar(i)}
              >
                <TableCell padding="checkbox"><Checkbox size="small" checked={e.ativo} disabled /></TableCell>
                <TableCell>{descricaoTipo(e.tipo)}{e.padrao ? ' (padrão)' : ''}</TableCell>
                <TableCell>{formatarCep(e.cep)}</TableCell>
                <TableCell>{e.tipoLogradouro}</TableCell>
                <TableCell>{e.logradouro}</TableCell>
                <TableCell>{e.numero}</TableCell>
                <TableCell>{e.complemento}</TableCell>
                <TableCell>{e.caixaPostal}</TableCell>
                <TableCell>{e.bairro}</TableCell>
                <TableCell>{e.cidade}</TableCell>
                <TableCell>{e.uf}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>

      {edicao && (
        <EnderecoDialogo
          aberto
          inicial={edicao.endereco}
          parametroBairro={parametroBairro}
          onConfirmar={confirmar}
          onCancelar={() => setEdicao(null)}
        />
      )}
    </Box>
  );
};
