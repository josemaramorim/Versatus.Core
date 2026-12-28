import React, { useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Box,
  Card,
  CardContent,
  Checkbox,
  FormControl,
  FormControlLabel,
  Grid,
  InputLabel,
  MenuItem,
  Select,
  TextField,
  Tooltip,
} from '@mui/material';
import { useCurrentTabId, useTabs } from '../../../context/TabsContext';
import type { CadastroModalMode } from '../../../types/cadastro';
import { buscarDisponibilidades } from './edicao';
import { MSG, sequencialTravado, validarTipoDocumento } from './schema';
import type { IDisponibilidade, ITipoDocumentoForm } from './types';

// Formulário do tipo de documento (aba Geral) — docs/spec_ftipodocumento.md §5.2/§5.3 (E5-T09b0b).

export interface ITipoDocumentoFormProps {
  mode: CadastroModalMode;
  record: ITipoDocumentoForm;
  onSave: (dados: ITipoDocumentoForm) => void;
}

export const TipoDocumentoForm: React.FC<ITipoDocumentoFormProps> = ({ mode, record, onSave }) => {
  const somenteLeitura = mode === 'view' || mode === 'delete';
  const [dados, setDados] = useState<ITipoDocumentoForm>(record);
  const [disponibilidades, setDisponibilidades] = useState<IDisponibilidade[]>([]);
  const [erros, setErros] = useState<string[]>([]);
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  useEffect(() => setDados(record), [record]);

  useEffect(() => {
    let ativo = true;
    void buscarDisponibilidades().then((l) => ativo && setDisponibilidades(l));
    return () => {
      ativo = false;
    };
  }, []);

  const alterado = useMemo(() => JSON.stringify(dados) !== JSON.stringify(record), [dados, record]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  // UI-T01 — a trava vem do registro gravado (o que o servidor confere na VAL-TD-06)
  const travado = sequencialTravado(record);

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    const mensagens = validarTipoDocumento(dados, disponibilidades.map((d) => d.idDisponibilidade), record);
    setErros(mensagens);
    if (mensagens.length > 0) return;
    if (tabId) marcarDirty(tabId, false);
    onSave(dados);
  };

  const erroDescricao = erros.find((m) => m === MSG.descricaoObrigatoria || m === MSG.descricaoTamanho);
  const erroSigla = erros.find((m) => m === MSG.siglaObrigatoria || m === MSG.siglaTamanho);

  return (
    <Box component="form" onSubmit={enviar} noValidate>
      <button id="crud-submit-btn" type="submit" style={{ display: 'none' }} />
      <Card variant="outlined">
        <CardContent>
          {erros.length > 0 && (
            <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>
              {erros.join('\n')}
            </Alert>
          )}
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 2 }}>
              <TextField
                label="Código"
                value={dados.idTipoDocumento || ''}
                size="small"
                fullWidth
                slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 8 }}>
              <TextField
                label="Descrição"
                value={dados.descricao}
                onChange={(e) => setDados((d) => ({ ...d, descricao: e.target.value }))}
                size="small"
                fullWidth
                required
                disabled={somenteLeitura}
                error={Boolean(erroDescricao)}
                helperText={erroDescricao}
                slotProps={{ htmlInput: { maxLength: 100 } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 2 }}>
              <FormControlLabel
                label="Ativo"
                disabled={somenteLeitura}
                control={<Checkbox checked={dados.ativo} onChange={(e) => setDados((d) => ({ ...d, ativo: e.target.checked }))} />}
              />
            </Grid>

            <Grid size={{ xs: 12, sm: 2 }}>
              <TextField
                label="Sigla"
                value={dados.siglaDocumento}
                onChange={(e) => setDados((d) => ({ ...d, siglaDocumento: e.target.value }))}
                size="small"
                fullWidth
                required
                disabled={somenteLeitura}
                error={Boolean(erroSigla)}
                helperText={erroSigla}
                slotProps={{ htmlInput: { maxLength: 5 } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 4 }}>
              <FormControl fullWidth size="small" required disabled={somenteLeitura}>
                <InputLabel>Disponibilidade</InputLabel>
                <Select
                  label="Disponibilidade"
                  value={disponibilidades.length > 0 ? dados.idDisponibilidade : ''}
                  onChange={(e) => setDados((d) => ({ ...d, idDisponibilidade: Number(String(e.target.value)) }))}
                >
                  {disponibilidades.map((d) => (
                    <MenuItem key={d.idDisponibilidade} value={d.idDisponibilidade}>
                      {d.descricao}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
            </Grid>
            <Grid size={{ xs: 12, sm: 4 }}>
              <Tooltip title={travado ? 'O sequencial deste tipo já gerou número e não pode ser desligado.' : ''}>
                <span>
                  <FormControlLabel
                    label="Gerar sequencial"
                    disabled={somenteLeitura || travado}
                    control={
                      <Checkbox checked={dados.sequencial} onChange={(e) => setDados((d) => ({ ...d, sequencial: e.target.checked }))} />
                    }
                  />
                </span>
              </Tooltip>
            </Grid>
          </Grid>
        </CardContent>
      </Card>
    </Box>
  );
};
