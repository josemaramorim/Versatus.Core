import React, { useEffect, useMemo, useRef, useState } from 'react';
import {
  Alert,
  Box,
  Button,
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
import { buscarProcessos, camposDoProcesso, inserirMarcacao, trocarProcesso } from './edicao';
import { MSG, validarHistorico } from './schema';
import type { IHistoricoPadraoForm, IProcessoHistorico } from './types';

// Formulário do histórico padrão (aba Geral) — docs/spec_fhistoricopadrao.md §5.2/§5.3 (E5-T09b0a).

export interface IHistoricoPadraoFormProps {
  mode: CadastroModalMode;
  record: IHistoricoPadraoForm;
  onSave: (dados: IHistoricoPadraoForm) => void;
}

export const HistoricoPadraoForm: React.FC<IHistoricoPadraoFormProps> = ({ mode, record, onSave }) => {
  const somenteLeitura = mode === 'view' || mode === 'delete';
  const [dados, setDados] = useState<IHistoricoPadraoForm>(record);
  const [processos, setProcessos] = useState<IProcessoHistorico[]>([]);
  const [campo, setCampo] = useState<string | null>(null);
  const [erros, setErros] = useState<string[]>([]);
  const texto = useRef<HTMLTextAreaElement | null>(null);
  const cursor = useRef<number | null>(null);
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  useEffect(() => setDados(record), [record]);

  useEffect(() => {
    let ativo = true;
    void buscarProcessos().then((l) => ativo && setProcessos(l));
    return () => {
      ativo = false;
    };
  }, []);

  // UI-H02 — campos do processo escolhido, com o primeiro já selecionado
  const campos = useMemo(() => camposDoProcesso(processos, dados.idProcesso), [processos, dados.idProcesso]);
  useEffect(() => setCampo(campos[0] ?? null), [campos]);

  const alterado = useMemo(() => JSON.stringify(dados) !== JSON.stringify(record), [dados, record]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  // UI-H03 — depois de inserir, o cursor fica logo após a marcação
  useEffect(() => {
    if (cursor.current == null || !texto.current) return;
    texto.current.focus();
    texto.current.setSelectionRange(cursor.current, cursor.current);
    cursor.current = null;
  }, [dados.textoPadrao]);

  const adicionarCampo = () => {
    if (dados.idProcesso == null || !campo) return;
    const r = inserirMarcacao(dados.textoPadrao, texto.current?.selectionStart ?? (dados.textoPadrao ?? '').length, campo);
    cursor.current = r.cursor;
    setDados((d) => ({ ...d, textoPadrao: r.texto }));
  };

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    const mensagens = validarHistorico(dados, campos);
    setErros(mensagens);
    if (mensagens.length > 0) return;
    if (tabId) marcarDirty(tabId, false);
    onSave(dados);
  };

  const erroDescricao = erros.find((m) => m === MSG.descricaoObrigatoria || m === MSG.descricaoTamanho);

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
                value={dados.idHistoricoPadrao || ''}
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

            <Grid size={{ xs: 12, sm: 6 }}>
              <FormControl fullWidth size="small" disabled={somenteLeitura}>
                <InputLabel>Processo</InputLabel>
                <Select
                  label="Processo"
                  value={dados.idProcesso ?? ''}
                  onChange={(e) => {
                    const bruto = String(e.target.value);
                    const valor = bruto === '' ? null : Number(bruto);
                    setDados((d) => trocarProcesso(d, valor)); // UI-H01
                  }}
                >
                  {processos.map((p) => (
                    <MenuItem key={p.idProcesso} value={p.idProcesso}>
                      {p.descricao}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
            </Grid>
            {/* UI-H04 — campo e botão habilitados junto com o texto */}
            <Grid size={{ xs: 10, sm: 5 }}>
              <FormControl fullWidth size="small" disabled={somenteLeitura || campos.length === 0}>
                <InputLabel>Campo disponível</InputLabel>
                <Select label="Campo disponível" value={campo ?? ''} onChange={(e) => setCampo(String(e.target.value))}>
                  {campos.map((c) => (
                    <MenuItem key={c} value={c}>
                      {c}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
            </Grid>
            <Grid size={{ xs: 2, sm: 1 }}>
              <Tooltip title="Inserir o campo no histórico">
                <span>
                  <Button
                    variant="outlined"
                    fullWidth
                    onClick={adicionarCampo}
                    disabled={somenteLeitura || !campo}
                    sx={{ minWidth: 0, height: 40 }}
                  >
                    &gt;
                  </Button>
                </span>
              </Tooltip>
            </Grid>

            <Grid size={12}>
              <TextField
                label="Histórico"
                value={dados.textoPadrao ?? ''}
                onChange={(e) => setDados((d) => ({ ...d, textoPadrao: e.target.value }))}
                size="small"
                fullWidth
                multiline
                minRows={5}
                disabled={somenteLeitura}
                inputRef={texto}
                helperText="Use o campo disponível e o botão > para inserir as marcações do processo, como {Entidade}."
              />
            </Grid>
          </Grid>
        </CardContent>
      </Card>
    </Box>
  );
};
