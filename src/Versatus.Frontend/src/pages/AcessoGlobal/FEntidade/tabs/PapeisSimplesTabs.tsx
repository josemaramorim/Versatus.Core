// Papéis Prospecto, Outro e Contador — docs/spec_entidade_prospecto_outro_contador.md v1.0 (PC-D1).
import React, { useEffect, useState } from 'react';
import { Alert, Box, Checkbox, CircularProgress, FormControlLabel, Grid, TextField, Typography } from '@mui/material';
import { Controller, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { Lookup } from '../../../../components/common/Lookup/Lookup';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import { useParametroBool } from '../../../../hooks/useParametro';
import { deveLimparCpfCnpj } from '../cpfCnpj';
import {
  contadorDoBackend, mostraQuadroContador, mostraUsuarioPapel, papelCategoriaDoBackend, TAMANHO_CONTADOR,
  type IPapelAuditado,
} from '../papeisSimples';

type CampoPapel = 'prospecto' | 'outro' | 'contador';

/** Carrega a aba uma vez por entidade; setValue (não resetField), como nas abas Cliente e Representante. */
function useCarregarPapel(campo: CampoPapel, idEntidade: number, converter: (d: any) => unknown) {
  const { getValues, setValue } = useFormContext<IEntidadeForm>();
  const [erro, setErro] = useState<string | null>(null);
  useEffect(() => {
    if (getValues(campo)) return;
    let ativo = true;
    fetch(buildApiEndpoint(`/api/Entidade/${idEntidade || 0}/${campo}`), { headers: getApiHeaders() })
      .then(async (r) => {
        if (!r.ok) throw new Error();
        const dados = converter(await r.json());
        if (ativo) setValue(campo, dados as never, { shouldDirty: false });
      })
      .catch(() => ativo && setErro('Não foi possível carregar os dados do papel.'));
    return () => {
      ativo = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [campo, idEntidade]);
  return erro;
}

/** Quadro "Usuário" (inclusão e alteração, só leitura), só com o papel gravado. */
const QuadroUsuario: React.FC<{ papel: IPapelAuditado }> = ({ papel }) => {
  if (!mostraUsuarioPapel(papel)) return null;
  const data = (v: string | null) => (v ? new Date(v).toLocaleDateString('pt-BR') : '');
  const hora = (v: string | null) => (v ? new Date(v).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) : '');
  return (
    <Box sx={{ mt: 3 }}>
      <Typography variant="subtitle2" sx={{ mb: 1 }}>Usuário</Typography>
      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário inclusão" value={papel.usuarioInclusao ?? ''} /></Grid>
        <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data inclusão" value={data(papel.dataInclusao)} /></Grid>
        <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora inclusão" value={hora(papel.horaInclusao)} /></Grid>
        <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário alteração" value={papel.usuarioAlteracao ?? ''} /></Grid>
        <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data alteração" value={data(papel.dataAlteracao)} /></Grid>
        <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora alteração" value={hora(papel.horaAlteracao)} /></Grid>
      </Grid>
    </Box>
  );
};

const CampoAtivo: React.FC<{ name: `${CampoPapel}.ativo`; isBrowse: boolean }> = ({ name, isBrowse }) => {
  const { control } = useFormContext<IEntidadeForm>();
  return (
    <Controller name={name} control={control}
      render={({ field }) => (
        <FormControlLabel label="Ativo" disabled={isBrowse}
          control={<Checkbox checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} />} />
      )} />
  );
};

const Carregando: React.FC<{ erro: string | null }> = ({ erro }) =>
  erro ? <Box sx={{ p: 2 }}><Alert severity="error">{erro}</Alert></Box>
    : <Box sx={{ p: 3, textAlign: 'center' }}><CircularProgress size={28} /></Box>;

/** Abas Prospecto e Outro (UI-PO-01): Categoria, Ativo e o quadro de usuário. */
export const PapelCategoriaTab: React.FC<{ campo: 'prospecto' | 'outro'; isBrowse: boolean; idEntidade: number }> = ({ campo, isBrowse, idEntidade }) => {
  const { control, watch } = useFormContext<IEntidadeForm>();
  const papel = watch(campo);
  const erro = useCarregarPapel(campo, idEntidade, papelCategoriaDoBackend);
  if (!papel) return <Carregando erro={erro} />;
  return (
    <Box sx={{ p: 2 }}>
      <Grid container spacing={2} sx={{ alignItems: 'center' }}>
        <Grid size={{ xs: 12, sm: 8 }}>
          <Controller name={`${campo}.idCategoria`} control={control}
            render={({ field }) => (
              <Lookup tipo="categoria" label="Categoria" value={field.value ?? null} disabled={isBrowse}
                onChange={(id) => field.onChange(id ?? null)} />
            )} />
        </Grid>
        <Grid size={{ xs: 12, sm: 4 }}><CampoAtivo name={`${campo}.ativo`} isBrowse={isBrowse} /></Grid>
      </Grid>
      <QuadroUsuario papel={papel} />
    </Box>
  );
};

/** Aba Contador (UI-CT-01): CRC, Ativo, Nome/CPF do contador (só jurídica) e o quadro de usuário. */
export const PapelContadorTab: React.FC<{ isBrowse: boolean; idEntidade: number }> = ({ isBrowse, idEntidade }) => {
  const { control, watch, setValue } = useFormContext<IEntidadeForm>();
  const contador = watch('contador');
  const juridica = mostraQuadroContador(watch('tipoPessoa'));
  const aceitaCpfInvalido = useParametroBool('ACEITACNPJCPFINVALIDO');
  const erro = useCarregarPapel('contador', idEntidade, contadorDoBackend);
  if (!contador) return <Carregando erro={erro} />;

  // VAL-CT-02: CPF inválido com AceitaCnpjCpfInvalido ligado — pergunta ao sair do campo; "Não" limpa.
  const sairCpf = () => {
    if (deveLimparCpfCnpj(contador.cpfContador, aceitaCpfInvalido, (q) => window.confirm(q)))
      setValue('contador.cpfContador', '', { shouldDirty: true });
  };

  return (
    <Box sx={{ p: 2 }}>
      <Grid container spacing={2} sx={{ alignItems: 'center' }}>
        <Grid size={{ xs: 12, sm: 8 }}>
          <Controller name="contador.crc" control={control}
            render={({ field }) => (
              <TextField {...field} fullWidth required label="CRC" disabled={isBrowse} value={field.value ?? ''}
                slotProps={{ htmlInput: { maxLength: TAMANHO_CONTADOR.crc } }} />
            )} />
        </Grid>
        <Grid size={{ xs: 12, sm: 4 }}><CampoAtivo name="contador.ativo" isBrowse={isBrowse} /></Grid>
      </Grid>

      {juridica && (
        <Box sx={{ mt: 3 }}>
          <Typography variant="subtitle2" sx={{ mb: 1 }}>Contador</Typography>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 8 }}>
              <Controller name="contador.nomeContador" control={control}
                render={({ field }) => (
                  <TextField {...field} fullWidth label="Nome contador" disabled={isBrowse} value={field.value ?? ''}
                    slotProps={{ htmlInput: { maxLength: TAMANHO_CONTADOR.nome } }} />
                )} />
            </Grid>
            <Grid size={{ xs: 12, sm: 4 }}>
              <Controller name="contador.cpfContador" control={control}
                render={({ field }) => (
                  <TextField {...field} fullWidth label="CPF" disabled={isBrowse} value={field.value ?? ''} onBlur={sairCpf}
                    slotProps={{ htmlInput: { maxLength: 14 } }} />
                )} />
            </Grid>
          </Grid>
        </Box>
      )}

      <QuadroUsuario papel={contador} />
    </Box>
  );
};
