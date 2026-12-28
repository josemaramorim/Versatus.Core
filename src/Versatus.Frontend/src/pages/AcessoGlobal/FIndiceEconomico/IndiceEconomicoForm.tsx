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
import { buscarEnumerados } from './edicao';
import { MSG, tipoCorrecaoTravado, validarIndiceEconomico } from './schema';
import type { IEnumerados, IIndiceEconomicoForm, IOpcao } from './types';

// Formulário do índice econômico — docs/spec_findiceeconomico.md §5.2/§5.3 (E5-T09b0c0).

export interface IIndiceEconomicoFormProps {
  mode: CadastroModalMode;
  record: IIndiceEconomicoForm;
  onSave: (dados: IIndiceEconomicoForm) => void;
}

const NAO_INFORMADO = 'Não informado';

interface ISelectEnumProps {
  label: string;
  valor: number | null;
  opcoes: IOpcao[];
  disabled: boolean;
  onChange: (v: number) => void;
}

/** O 0/nulo do banco aparece como "Não informado", mas não é oferecido como opção (Regra 19). */
const SelectEnum: React.FC<ISelectEnumProps> = ({ label, valor, opcoes, disabled, onChange }) => {
  const naoInformado = !valor;
  return (
    <FormControl fullWidth size="small" disabled={disabled}>
      <InputLabel shrink>{label}</InputLabel>
      <Select
        label={label}
        notched
        displayEmpty
        value={opcoes.length > 0 ? (valor ?? 0) : ''}
        renderValue={(v) => (naoInformado ? NAO_INFORMADO : (opcoes.find((o) => o.id === v)?.descricao ?? `#${v}`))}
        onChange={(e) => onChange(Number(String(e.target.value)))}
      >
        {naoInformado && (
          <MenuItem value={0} disabled sx={{ display: 'none' }}>
            {NAO_INFORMADO}
          </MenuItem>
        )}
        {opcoes.map((o) => (
          <MenuItem key={o.id} value={o.id}>
            {o.descricao}
          </MenuItem>
        ))}
      </Select>
    </FormControl>
  );
};

export const IndiceEconomicoForm: React.FC<IIndiceEconomicoFormProps> = ({ mode, record, onSave }) => {
  const somenteLeitura = mode === 'view' || mode === 'delete';
  const [dados, setDados] = useState<IIndiceEconomicoForm>(record);
  const [enumerados, setEnumerados] = useState<IEnumerados>({ tiposIndice: [], tiposCorrecao: [], modosCorrecao: [] });
  const [erros, setErros] = useState<string[]>([]);
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  useEffect(() => setDados(record), [record]);

  useEffect(() => {
    let ativo = true;
    void buscarEnumerados().then((l) => ativo && setEnumerados(l));
    return () => {
      ativo = false;
    };
  }, []);

  const alterado = useMemo(() => JSON.stringify(dados) !== JSON.stringify(record), [dados, record]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  // UI-I01 — a trava vem do registro gravado (o que o servidor confere na VAL-IE-05)
  const travado = tipoCorrecaoTravado(record);

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    const mensagens = validarIndiceEconomico(
      dados,
      {
        tiposIndice: enumerados.tiposIndice.map((o) => o.id),
        tiposCorrecao: enumerados.tiposCorrecao.map((o) => o.id),
        modosCorrecao: enumerados.modosCorrecao.map((o) => o.id),
      },
      record.idIndiceEconomico ? record : undefined,
    );
    setErros(mensagens);
    if (mensagens.length > 0) return;
    if (tabId) marcarDirty(tabId, false);
    onSave(dados);
  };

  const erroDescricao = erros.find((m) => m === MSG.descricaoObrigatoria || m === MSG.descricaoTamanho);
  const erroSigla = erros.find((m) => m === MSG.siglaObrigatoria || m === MSG.siglaTamanho);
  const erroDecimais = erros.find((m) => m === MSG.decimais);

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
                value={dados.idIndiceEconomico || ''}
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
                slotProps={{ htmlInput: { maxLength: 50 } }}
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
                value={dados.sigla}
                onChange={(e) => setDados((d) => ({ ...d, sigla: e.target.value }))}
                size="small"
                fullWidth
                required
                disabled={somenteLeitura}
                error={Boolean(erroSigla)}
                helperText={erroSigla}
                slotProps={{ htmlInput: { maxLength: 10 } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              <SelectEnum
                label="Tipo índice"
                valor={dados.idTipoIndice}
                opcoes={enumerados.tiposIndice}
                disabled={somenteLeitura}
                onChange={(v) => setDados((d) => ({ ...d, idTipoIndice: v }))}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              <Tooltip title={travado ? 'Este índice tem valores lançados: exclua os valores para trocar o tipo de correção.' : ''}>
                <span>
                  <SelectEnum
                    label="Tipo correção"
                    valor={dados.idTipoCorrecao}
                    opcoes={enumerados.tiposCorrecao}
                    disabled={somenteLeitura || travado}
                    onChange={(v) => setDados((d) => ({ ...d, idTipoCorrecao: v }))}
                  />
                </span>
              </Tooltip>
            </Grid>
            <Grid size={{ xs: 12, sm: 2 }}>
              <TextField
                label="Decimais"
                type="number"
                value={dados.casasDecimais}
                onChange={(e) => setDados((d) => ({ ...d, casasDecimais: Number(e.target.value) }))}
                size="small"
                fullWidth
                disabled={somenteLeitura}
                error={Boolean(erroDecimais)}
                helperText={erroDecimais}
                slotProps={{ htmlInput: { min: 0, max: 5, step: 1 } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 4 }}>
              <SelectEnum
                label="Em dias não úteis"
                valor={dados.idModoCorrecao}
                opcoes={enumerados.modosCorrecao}
                disabled={somenteLeitura}
                onChange={(v) => setDados((d) => ({ ...d, idModoCorrecao: v }))}
              />
            </Grid>
          </Grid>
        </CardContent>
      </Card>
    </Box>
  );
};
