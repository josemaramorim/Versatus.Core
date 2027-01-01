// Papel Representante — docs/spec_entidade_representante.md v1.0 (RP-D1).
import React, { useEffect, useState } from 'react';
import { Alert, Box, Checkbox, CircularProgress, FormControlLabel, Grid, TextField, Typography } from '@mui/material';
import { Controller, useFormContext } from 'react-hook-form';
import type { IEntidadeForm } from '../types';
import { Lookup } from '../../../../components/common/Lookup/Lookup';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import { mostraUsuarioRepresentante, representanteDoBackend } from '../representante';

export const PapelRepresentanteTab: React.FC<{ isBrowse: boolean; idEntidade: number }> = ({ isBrowse, idEntidade }) => {
  const { control, watch, getValues, setValue } = useFormContext<IEntidadeForm>();
  const representante = watch('representante');
  const [erro, setErro] = useState<string | null>(null);

  // Carregado uma vez por entidade; setValue (não resetField), como na aba Cliente.
  useEffect(() => {
    if (getValues('representante')) return;
    let ativo = true;
    fetch(buildApiEndpoint(`/api/Entidade/${idEntidade || 0}/representante`), { headers: getApiHeaders() })
      .then(async (r) => {
        if (!r.ok) throw new Error();
        const dados = representanteDoBackend(await r.json());
        if (ativo) setValue('representante', dados, { shouldDirty: false });
      })
      .catch(() => ativo && setErro('Não foi possível carregar os dados do representante.'));
    return () => {
      ativo = false;
    };
  }, [idEntidade, getValues, setValue]);

  if (erro) return <Box sx={{ p: 2 }}><Alert severity="error">{erro}</Alert></Box>;
  if (!representante) return <Box sx={{ p: 3, textAlign: 'center' }}><CircularProgress size={28} /></Box>;

  const data = (v: string | null) => (v ? new Date(v).toLocaleDateString('pt-BR') : '');
  const hora = (v: string | null) => (v ? new Date(v).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) : '');

  return (
    <Box sx={{ p: 2 }}>
      <Grid container spacing={2} sx={{ alignItems: 'center' }}>
        <Grid size={{ xs: 12, sm: 8 }}>
          <Controller
            name="representante.idCategoria"
            control={control}
            render={({ field }) => (
              <Lookup tipo="categoria" label="Categoria" value={field.value ?? null} disabled={isBrowse}
                onChange={(id) => field.onChange(id ?? null)} />
            )}
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 4 }}>
          <Controller
            name="representante.ativo"
            control={control}
            render={({ field }) => (
              <FormControlLabel label="Ativo" disabled={isBrowse}
                control={<Checkbox checked={!!field.value} onChange={(e) => field.onChange(e.target.checked)} />} />
            )}
          />
        </Grid>
      </Grid>

      {mostraUsuarioRepresentante(representante) && (
        <Box sx={{ mt: 3 }}>
          <Typography variant="subtitle2" sx={{ mb: 1 }}>Usuário</Typography>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário inclusão" value={representante.usuarioInclusao ?? ''} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data inclusão" value={data(representante.dataInclusao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora inclusão" value={hora(representante.horaInclusao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Usuário alteração" value={representante.usuarioAlteracao ?? ''} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Data alteração" value={data(representante.dataAlteracao)} /></Grid>
            <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth disabled label="Hora alteração" value={hora(representante.horaAlteracao)} /></Grid>
          </Grid>
        </Box>
      )}
    </Box>
  );
};
