import React, { useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  Checkbox,
  DialogActions,
  DialogContent,
  DialogTitle,
  FormControlLabel,
  Grid,
  IconButton,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Tabs,
  TextField,
  Typography,
} from '@mui/material';
import { Pencil, Plus, Trash2 } from 'lucide-react';
import { useCurrentTabId, useTabs } from '../../../context/TabsContext';
import type { CadastroModalMode } from '../../../types/cadastro';
import { DialogoResponsivo } from '../../../components/common/DialogoResponsivo';
import { buscarContexto } from './edicao';
import { MSG, temFiltro, validarTipoComissao, valorBinario } from './schema';
import { APLICACAO_REGRA, FILTROS_REGRA, regraVazia } from './types';
import type { IRegraComissao, ITipoComissaoForm } from './types';

// Formulário do tipo de comissão — docs/spec_ftipocomissao.md §5 (TC-D1, TC-D2, TC-D5).

export interface ITipoComissaoFormProps {
  mode: CadastroModalMode;
  record: ITipoComissaoForm;
  onSave: (dados: ITipoComissaoForm) => void;
}

const data = (v: string | null) => (v ? new Date(v).toLocaleDateString('pt-BR') : '');
const hora = (v: string | null) => (v ? new Date(v).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }) : '');

/** Diálogo "Parametrização da regra da comissão" (FTipoRegraComissao). TR-02: recusa confirmar sem filtro. */
const DialogoRegra: React.FC<{
  regra: IRegraComissao | null;
  onFechar: () => void;
  onConfirmar: (r: IRegraComissao) => void;
}> = ({ regra, onFechar, onConfirmar }) => {
  const [r, setR] = useState<IRegraComissao>(regra ?? regraVazia());
  const [erro, setErro] = useState<string | null>(null);
  useEffect(() => {
    setR(regra ?? regraVazia());
    setErro(null);
  }, [regra]);

  const marca = (campo: keyof IRegraComissao, rotulo: string) => (
    <FormControlLabel
      key={campo}
      label={rotulo}
      control={<Checkbox checked={!!r[campo]} onChange={(e) => setR((x) => ({ ...x, [campo]: e.target.checked }))} />}
    />
  );

  const confirmar = () => {
    if (!temFiltro(r)) {
      setErro(MSG.filtroRegra);
      return;
    }
    onConfirmar({ ...r, valorBinario: valorBinario(r) });
  };

  return (
    <DialogoResponsivo open={regra !== null} onClose={onFechar} maxWidth="md" fullWidth>
      <DialogTitle>Parametrização da regra da comissão</DialogTitle>
      <DialogContent dividers>
        {erro && <Alert severity="warning" sx={{ mb: 2 }}>{erro}</Alert>}
        <TextField
          label="Ordem de execução da regra do tipo de comissão"
          type="number"
          size="small"
          value={r.prioridade}
          onChange={(e) => setR((x) => ({ ...x, prioridade: Number(e.target.value) || 0 }))}
          slotProps={{ htmlInput: { step: 1 } }}
          sx={{ mb: 2, minWidth: 320 }}
        />
        <Typography variant="subtitle2">Procedimento para aplicação da regra de comissão encontrada</Typography>
        <Box sx={{ display: 'flex', flexDirection: 'column', mb: 2 }}>
          {marca('assumirPercentual', APLICACAO_REGRA[0].rotulo)}
          <Typography variant="caption" color="text.secondary" sx={{ ml: 4 }}>
            Caso desmarcado opção acima será incrementado o % indicado na regra de comissão
          </Typography>
          {marca('utilizaPercentualPadrao', APLICACAO_REGRA[1].rotulo)}
          {marca('sairRegraComissao', APLICACAO_REGRA[2].rotulo)}
        </Box>
        <Typography variant="subtitle2">Buscar regra que contenha o(s) filtro(s) :</Typography>
        <Grid container>
          {FILTROS_REGRA.map((f) => (
            <Grid key={f.campo} size={{ xs: 12, sm: 6 }}>{marca(f.campo, f.rotulo)}</Grid>
          ))}
        </Grid>
      </DialogContent>
      <DialogActions>
        <Button onClick={onFechar}>Cancelar</Button>
        <Button variant="contained" onClick={confirmar}>OK</Button>
      </DialogActions>
    </DialogoResponsivo>
  );
};

export const TipoComissaoForm: React.FC<ITipoComissaoFormProps> = ({ mode, record, onSave }) => {
  const somenteLeitura = mode === 'view' || mode === 'delete';
  const [dados, setDados] = useState<ITipoComissaoForm>(record);
  const [erros, setErros] = useState<string[]>([]);
  const [aba, setAba] = useState(0);
  const [mostraRegras, setMostraRegras] = useState(false);
  const [editando, setEditando] = useState<{ indice: number; regra: IRegraComissao } | null>(null);
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  useEffect(() => setDados(record), [record]);

  // TC-07: a aba Tipo regra só aparece com CalculoComissao = Avançado.
  useEffect(() => {
    let ativo = true;
    void buscarContexto().then((c) => ativo && setMostraRegras(c.mostraRegras));
    return () => {
      ativo = false;
    };
  }, []);

  const alterado = useMemo(() => JSON.stringify(dados) !== JSON.stringify(record), [dados, record]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    const mensagens = validarTipoComissao(dados);
    setErros(mensagens);
    if (mensagens.length > 0) return;
    if (tabId) marcarDirty(tabId, false);
    onSave(dados);
  };

  const confirmarRegra = (r: IRegraComissao) => {
    setDados((d) => {
      const regras = [...d.regras];
      if (editando && editando.indice >= 0) regras[editando.indice] = r;
      else regras.push(r);
      regras.sort((a, b) => a.prioridade - b.prioridade); // TR-04
      return { ...d, regras };
    });
    setEditando(null);
  };

  const percentual = (campo: 'percentualVenda' | 'percentualRecebimento', rotulo: string) => (
    <TextField
      label={rotulo}
      type="number"
      size="small"
      fullWidth
      value={dados[campo]}
      disabled={somenteLeitura}
      onChange={(e) => setDados((d) => ({ ...d, [campo]: e.target.value === '' ? 0 : Number(e.target.value) }))}
      slotProps={{ htmlInput: { min: 0, max: 100, step: 0.01 } }}
    />
  );

  return (
    <Box component="form" onSubmit={enviar} noValidate>
      <button id="crud-submit-btn" type="submit" style={{ display: 'none' }} />
      {erros.length > 0 && (
        <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>
          {erros.join('\n')}
        </Alert>
      )}
      <Tabs value={aba} onChange={(_, v) => setAba(v)} variant="scrollable" scrollButtons="auto" allowScrollButtonsMobile sx={{ mb: 1 }}>
        <Tab label="Geral" value={0} />
        {mostraRegras && <Tab label="Tipo regra" value={1} />}
      </Tabs>

      {aba === 0 && (
        <Card variant="outlined">
          <CardContent>
            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 2 }}>
                <TextField
                  label="Código"
                  value={dados.idTipoComissao || ''}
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
                  error={erros.includes(MSG.descricaoObrigatoria)}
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
            </Grid>

            <Typography variant="subtitle2" sx={{ mt: 3, mb: 1 }}>Disponibilizar a comissão proporcionalmente</Typography>
            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 4 }}>{percentual('percentualVenda', '% na venda')}</Grid>
              <Grid size={{ xs: 12, sm: 4 }}>{percentual('percentualRecebimento', '% na liquidação')}</Grid>
            </Grid>

            {!!dados.idTipoComissao && (
              <Box sx={{ mt: 3 }}>
                <Typography variant="subtitle2" sx={{ mb: 1 }}>Usuário</Typography>
                <Grid container spacing={2}>
                  <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth size="small" disabled label="Usuário inclusão" value={dados.usuarioInclusao ?? ''} /></Grid>
                  <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth size="small" disabled label="Data inclusão" value={data(dados.dataInclusao)} /></Grid>
                  <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth size="small" disabled label="Hora inclusão" value={hora(dados.horaInclusao)} /></Grid>
                  <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth size="small" disabled label="Usuário alteração" value={dados.usuarioAlteracao ?? ''} /></Grid>
                  <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth size="small" disabled label="Data alteração" value={data(dados.dataAlteracao)} /></Grid>
                  <Grid size={{ xs: 12, sm: 4 }}><TextField fullWidth size="small" disabled label="Hora alteração" value={hora(dados.horaAlteracao)} /></Grid>
                </Grid>
              </Box>
            )}
          </CardContent>
        </Card>
      )}

      {aba === 1 && mostraRegras && (
        <Card variant="outlined">
          <CardContent>
            <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 2 }}>
              <Typography variant="subtitle2">Definir a parametrização da regra de comissão</Typography>
              <Button size="small" variant="outlined" startIcon={<Plus size={16} />} disabled={somenteLeitura}
                onClick={() => setEditando({ indice: -1, regra: regraVazia() })}>
                Adicionar
              </Button>
            </Box>
            <TableContainer sx={{ overflowX: 'auto' }}>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Prioridade</TableCell>
                    {APLICACAO_REGRA.slice(1, 2).map((m) => <TableCell key={m.campo}>{m.titulo}</TableCell>)}
                    {FILTROS_REGRA.map((f) => <TableCell key={f.campo}>{f.titulo}</TableCell>)}
                    <TableCell>{APLICACAO_REGRA[0].titulo}</TableCell>
                    <TableCell>{APLICACAO_REGRA[2].titulo}</TableCell>
                    <TableCell />
                  </TableRow>
                </TableHead>
                <TableBody>
                  {dados.regras.map((r, i) => (
                    <TableRow key={`${r.idTipoComissaoRegra}-${i}`}>
                      <TableCell>{r.prioridade}</TableCell>
                      <TableCell>{r.utilizaPercentualPadrao ? 'Sim' : ''}</TableCell>
                      {FILTROS_REGRA.map((f) => <TableCell key={f.campo}>{r[f.campo] ? 'Sim' : ''}</TableCell>)}
                      <TableCell>{r.assumirPercentual ? 'Sim' : ''}</TableCell>
                      <TableCell>{r.sairRegraComissao ? 'Sim' : ''}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>
                        <IconButton size="small" disabled={somenteLeitura} aria-label="Alterar regra"
                          onClick={() => setEditando({ indice: i, regra: r })}><Pencil size={16} /></IconButton>
                        <IconButton size="small" disabled={somenteLeitura} aria-label="Excluir regra"
                          onClick={() => setDados((d) => ({ ...d, regras: d.regras.filter((_, j) => j !== i) }))}>
                          <Trash2 size={16} />
                        </IconButton>
                      </TableCell>
                    </TableRow>
                  ))}
                  {dados.regras.length === 0 && (
                    <TableRow><TableCell colSpan={FILTROS_REGRA.length + 5}>Nenhuma regra.</TableCell></TableRow>
                  )}
                </TableBody>
              </Table>
            </TableContainer>
          </CardContent>
        </Card>
      )}

      <DialogoRegra regra={editando?.regra ?? null} onFechar={() => setEditando(null)} onConfirmar={confirmarRegra} />
    </Box>
  );
};
