import React, { useCallback, useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Box,
  Card,
  CardContent,
  Checkbox,
  CircularProgress,
  FormControl,
  FormControlLabel,
  FormHelperText,
  Grid,
  InputLabel,
  MenuItem,
  Paper,
  Select,
  Stack,
  Tab,
  Tabs,
  TextField,
  Typography,
} from '@mui/material';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import { useCurrentTabId, useTabs } from '../../../context/TabsContext';
import { useEnumOptions } from '../../../hooks/useEnums';
import type { CadastroModalMode } from '../../../types/cadastro';
import { Lookup } from '../../../components/common/Lookup';
import type { IItemLookup } from '../../../components/common/Lookup';
import { porId } from '../FDocumento/buscas';
import { formatarData } from '../FDocumento/formatacao';
import {
  buscarCaixasBanco,
  buscarChequeEmitido,
  editar,
  paraEdicao,
  podeEditarCaixaBanco,
  tipoOperacaoDaConta,
  travaAlteracao,
} from './edicao';
import type { ICaixaLookup, IChequeEmitido } from './edicao';
import { movimentoSchema } from './schema';
import { CONTA_TIPO, ENUM_PAI, PAPEL_POR_TIPO_ENTIDADE, PROCESSO_ORIGEM } from './types';
import type { IMovimentoEdicao, IMovimentoForm } from './types';

// Edição do lançamento manual — docs/spec_fmovimentocaixabanco.md §5 (E5-T09a). IDs UI-Mxx / VAL-E5-xx: spec §5/§6.
// Valores padrão vêm sempre da API (`movimento/edicao/*`); a tela só repassa o que o usuário digita.

type Erros = Record<string, string>;

const USUARIOS = '/api/financeiro/lookups/usuarios';

/** UI-M06 — entidades pelo papel do tipo escolhido (sem tipo ou tipo sem papel: todas). */
const buscarEntidades = (papel: string | undefined) => async (texto: string): Promise<IItemLookup[]> => {
  const params = new URLSearchParams({ page: '1', limit: '20', search: texto, role: papel ?? '' });
  const [r, exato] = await Promise.all([
    fetch(buildApiEndpoint(`/api/Entidade/paginado?${params.toString()}`), { headers: getApiHeaders() }),
    porId('/api/Entidade', texto, 'idEntidade', 'nome'),
  ]);
  const dados = r.ok ? await r.json() : null;
  const lista: IItemLookup[] = (dados?.items ?? []).map((e: any) => ({ id: e.idEntidade, descricao: e.nome }));
  return [...exato, ...lista.filter((e) => !exato.some((x) => x.id === e.id))];
};

const dataCampo = (valor: string | null | undefined) => (valor ? valor.slice(0, 10) : '');
const horaCampo = (valor: string | null | undefined) => (valor && valor.includes('T') ? valor.split('T')[1].slice(0, 8) : '');

const numero = (texto: string): number | null => {
  if (texto.trim() === '') return null;
  const valor = Number(texto.replace(',', '.'));
  return Number.isNaN(valor) ? null : valor;
};

const SelectEnum: React.FC<{
  label: string;
  idPai: number;
  valor: number | null;
  onChange?: (valor: number) => void;
  required?: boolean;
  disabled?: boolean;
  erro?: string;
}> = ({ label, idPai, valor, onChange, required, disabled, erro }) => {
  const { options } = useEnumOptions(idPai);
  return (
    <FormControl fullWidth size="small" required={required} disabled={disabled} error={Boolean(erro)}>
      <InputLabel>{label}</InputLabel>
      <Select label={label} value={valor || ''} onChange={(e) => onChange?.(Number(e.target.value))}>
        {options.map((o) => (
          <MenuItem key={o.value} value={o.value}>
            {o.label}
          </MenuItem>
        ))}
      </Select>
      {erro && <FormHelperText>{erro}</FormHelperText>}
    </FormControl>
  );
};

/** Campo somente leitura (situação, domínio, dados do complemento). */
const Leitura: React.FC<{ label: string; valor: React.ReactNode }> = ({ label, valor }) => (
  <TextField
    label={label}
    value={valor ?? ''}
    variant="outlined"
    size="small"
    fullWidth
    slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
  />
);

/** Usuário, data e hora de um evento do complemento (inclusão, conciliação, desconciliação). */
const Evento: React.FC<{ titulo: string; usuario: number | null; data: string | null; hora: string | null }> = ({
  titulo,
  usuario,
  data,
  hora,
}) => (
  <Paper variant="outlined" sx={{ p: 2 }}>
    <Typography variant="subtitle2" sx={{ mb: 1.5 }}>
      {titulo}
    </Typography>
    <Grid container spacing={2}>
      <Grid size={{ xs: 12, sm: 6 }}>
        <Lookup tipo="usuario" label="Usuário" endpoint={USUARIOS} value={usuario} disabled onChange={() => undefined} />
      </Grid>
      <Grid size={{ xs: 6, sm: 3 }}>
        <Leitura label="Data" valor={formatarData(data)} />
      </Grid>
      <Grid size={{ xs: 6, sm: 3 }}>
        <Leitura label="Hora" valor={horaCampo(hora)} />
      </Grid>
    </Grid>
  </Paper>
);

export interface IMovimentoEdicaoFormProps {
  mode: CadastroModalMode;
  record: IMovimentoForm;
  onSave: (dados: IMovimentoForm) => void;
}

export const MovimentoEdicaoForm: React.FC<IMovimentoEdicaoFormProps> = ({ mode, record, onSave }) => {
  const inclusao = mode === 'insert';
  const [mov, setMov] = useState<IMovimentoEdicao | null>(null);
  const [original, setOriginal] = useState<IMovimentoEdicao | null>(null);
  const [caixaLiberado, setCaixaLiberado] = useState(true);
  const [tipoConta, setTipoConta] = useState<number | null>(null);
  const [cheque, setCheque] = useState<IChequeEmitido | null>(null);
  const [erroApi, setErroApi] = useState<string | null>(null);
  const [erros, setErros] = useState<Erros>({});
  const [ocupado, setOcupado] = useState(false);
  const [valorTexto, setValorTexto] = useState('');
  const [aba, setAba] = useState('principal');
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  // Carga: movimento novo (edicao/novo: data sugerida, período e caixa do período — FM-B1) ou o gravado.
  useEffect(() => {
    let ativo = true;
    const iniciar = async () => {
      if (!inclusao) {
        const atual = record.edicao ?? paraEdicao(record);
        if (ativo) {
          setMov(atual);
          setOriginal(atual);
        }
        return;
      }
      const [r, liberado] = await Promise.all([editar('novo'), podeEditarCaixaBanco()]);
      if (!ativo) return;
      setCaixaLiberado(liberado); // UI-M01
      if (r.ok) {
        setMov(r.movimento);
        setOriginal(r.movimento);
      } else setErroApi(r.mensagem);
    };
    void iniciar();
    return () => {
      ativo = false;
    };
  }, [inclusao, record]);

  // Tipo da conta atual: filtra as operações (UI-M02) e mostra a data de conciliação (UI-M05).
  useEffect(() => {
    let ativo = true;
    const id = mov?.idCaixaBanco ?? 0;
    if (!id) {
      setTipoConta(null);
      return;
    }
    void buscarCaixasBanco(String(id)).then((l) => ativo && setTipoConta(l.find((c) => c.id === id)?.idTipoConta ?? null));
    return () => {
      ativo = false;
    };
  }, [mov?.idCaixaBanco]);

  // UI-M07 — aba Cheque só no movimento gravado de cheque emitido.
  const temCheque = !inclusao && record.idProcessoOrigem === PROCESSO_ORIGEM.MovimentoChequeEmitido;
  useEffect(() => {
    let ativo = true;
    if (temCheque) void buscarChequeEmitido(record.idMovimentoFinanceiro).then((c) => ativo && setCheque(c));
    return () => {
      ativo = false;
    };
  }, [temCheque, record.idMovimentoFinanceiro]);

  useEffect(() => setValorTexto(mov?.valor == null ? '' : String(mov.valor)), [mov?.valor]);

  const alterado = useMemo(() => JSON.stringify(mov) !== JSON.stringify(original), [mov, original]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  /** Troca de campo com valor padrão: envia o movimento a `edicao/{rota}`; recusado, o campo fica como estava. */
  const aplicar = useCallback(async (rota: string, base: IMovimentoEdicao, extra: Record<string, unknown>) => {
    setOcupado(true);
    setErroApi(null);
    const r = await editar(rota, { movimento: base, ...extra });
    setOcupado(false);
    if (r.ok) setMov(r.movimento);
    else setErroApi(r.mensagem);
  }, []);

  const mudar = (parcial: Partial<IMovimentoEdicao>) => setMov((atual) => (atual ? { ...atual, ...parcial } : atual));

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    if (!mov) return;
    const resultado = movimentoSchema.safeParse(mov);
    if (!resultado.success) {
      const novos: Erros = {};
      resultado.error.issues.forEach((i) => {
        novos[i.path.join('.')] ??= i.message;
      });
      setErros(novos);
      setErroApi(resultado.error.issues.map((i) => i.message).filter((m, i, l) => l.indexOf(m) === i).join('\n'));
      return;
    }
    setErros({});
    setErroApi(null);
    if (tabId) marcarDirty(tabId, false);
    onSave({ ...record, idMovimentoFinanceiro: mov.idMovimentoFinanceiro, edicao: mov, confirmarSaldo: false });
  };

  if (!mov) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}>
        {erroApi ? <Alert severity="error">{erroApi}</Alert> : <CircularProgress />}
      </Box>
    );
  }

  const erro = (campo: string) => erros[campo];
  // UI-M10 — na alteração: 'tudo' bloqueado ou só histórico, documento e entidade.
  const trava = inclusao ? null : travaAlteracao(record);
  const soConsulta = trava === 'tudo';
  const entidadeTravada = soConsulta || (!inclusao && mov.lancaMovtoEntidade);
  const mostraDataConciliacao = tipoConta === CONTA_TIPO.Banco && Boolean(mov.dataConciliacao); // UI-M05

  const abas = [
    { id: 'principal', titulo: 'Principal' },
    ...(temCheque ? [{ id: 'cheque', titulo: 'Cheque' }] : []), // UI-M07
    ...(!inclusao ? [{ id: 'complemento', titulo: 'Complemento' }] : []), // UI-M09 (rateio oculto: UI-M08)
  ];
  const abaAtual = abas.some((a) => a.id === aba) ? aba : 'principal';

  return (
    <Box component="form" onSubmit={enviar} noValidate>
      <button id="crud-submit-btn" type="submit" style={{ display: 'none' }} />
      <button id="crud-reset-btn" type="button" style={{ display: 'none' }} onClick={() => original && setMov(original)} />
      {erroApi && (
        <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }} onClose={() => setErroApi(null)}>
          {erroApi}
        </Alert>
      )}
      {soConsulta && (
        <Alert severity="warning" sx={{ mb: 2 }}>
          Este movimento não pode ser alterado: origem diferente de caixa/banco ou transferência entre filiais.
        </Alert>
      )}

      <Card variant="outlined" sx={{ mb: 2 }}>
        <CardContent>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 6 }}>
              {/* UI-M01 / FM-B3 — conta recusada (vínculo do usuário, período) volta ao valor anterior. */}
              <Lookup tipo="caixaBanco"
                label="Caixa/banco"
                endpoint="caixa-banco"
                buscar={buscarCaixasBanco}
                value={mov.idCaixaBanco || null}
                required
                disabled={!inclusao || !caixaLiberado}
                error={Boolean(erro('idCaixaBanco'))}
                helperText={erro('idCaixaBanco') ?? (inclusao && !caixaLiberado ? 'O caixa/banco é o do período logado.' : undefined)}
                onChange={(id, item) => {
                  if ((item as ICaixaLookup | null)?.idTipoConta) setTipoConta((item as ICaixaLookup).idTipoConta);
                  void aplicar('caixa-banco', mov, { id: id ?? 0 });
                }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              {/* UI-M02 — só operações do tipo da conta; trocar aplica os padrões da operação. */}
              <Lookup tipo="operacao"
                label="Operação"
                endpoint={`/api/financeiro/lookups/operacoes?tipoOperacao=${tipoOperacaoDaConta(tipoConta)}`}
                value={mov.idOperacao || null}
                required
                disabled={!inclusao}
                error={Boolean(erro('idOperacao'))}
                helperText={erro('idOperacao')}
                onChange={(id) => void aplicar('operacao', mov, { id: id ?? 0 })}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              <TextField
                label="Data"
                type="date"
                value={dataCampo(mov.dataMovimento)}
                variant="outlined"
                size="small"
                fullWidth
                required
                disabled={!inclusao}
                error={Boolean(erro('dataMovimento'))}
                helperText={erro('dataMovimento')}
                onChange={(e) => mudar({ dataMovimento: e.target.value || null })}
                slotProps={{ inputLabel: { shrink: true } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              {/* UI-M03 — natureza só com PermiteAlterarNaturezaMovtoCaixaBanco (nível Perfil, ainda não suportado). */}
              <SelectEnum label="Natureza" idPai={ENUM_PAI.natureza} valor={mov.idNatureza} required disabled erro={erro('idNatureza')} />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              <TextField
                label="Valor"
                value={valorTexto}
                variant="outlined"
                size="small"
                fullWidth
                required
                disabled={!inclusao}
                error={Boolean(erro('valor'))}
                helperText={erro('valor')}
                onChange={(e) => setValorTexto(e.target.value)}
                onBlur={() => mudar({ valor: numero(valorTexto) })}
                slotProps={{ htmlInput: { inputMode: 'decimal' } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              <TextField
                label="Documento"
                value={mov.documento ?? ''}
                variant="outlined"
                size="small"
                fullWidth
                disabled={soConsulta}
                onChange={(e) => mudar({ documento: e.target.value || null })}
                slotProps={{ htmlInput: { maxLength: 50 } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              {/* UI-M04 / Q29 — sempre somente leitura: vem da operação (DÚVIDA-FM1). */}
              <FormControlLabel control={<Checkbox checked={mov.conciliado} disabled />} label="Conciliado" />
            </Grid>
            {mostraDataConciliacao && (
              <Grid size={{ xs: 12, sm: 3 }}>
                <Leitura label="Data conciliação" valor={formatarData(mov.dataConciliacao)} />
              </Grid>
            )}
            {!inclusao && (
              <>
                <Grid size={{ xs: 12, sm: 3 }}>
                  <SelectEnum label="Situação movimento" idPai={ENUM_PAI.situacao} valor={record.idSituacao} disabled />
                </Grid>
                <Grid size={{ xs: 12, sm: 3 }}>
                  <Leitura label="Id domínio período" valor={record.idDominioPeriodo ?? ''} />
                </Grid>
              </>
            )}
          </Grid>
        </CardContent>
      </Card>

      <Card variant="outlined">
        <CardContent>
          <Stack direction="row" spacing={2} sx={{ alignItems: 'center', mb: 2 }}>
            <Tabs value={abaAtual} onChange={(_, v) => setAba(v)} variant="scrollable" scrollButtons="auto" allowScrollButtonsMobile sx={{ flex: 1, minWidth: 0 }}>
              {abas.map((a) => (
                <Tab key={a.id} value={a.id} label={a.titulo} />
              ))}
            </Tabs>
            {ocupado && <CircularProgress size={20} />}
          </Stack>

          {abaAtual === 'principal' && (
            <Grid container spacing={2}>
              <Grid size={12}>
                <TextField
                  label="Histórico"
                  value={mov.historico ?? ''}
                  variant="outlined"
                  size="small"
                  fullWidth
                  multiline
                  minRows={3}
                  disabled={soConsulta}
                  onChange={(e) => mudar({ historico: e.target.value || null })}
                />
              </Grid>
              <Grid size={12}>
                <Paper variant="outlined" sx={{ p: 2 }}>
                  <FormControlLabel
                    control={
                      <Checkbox
                        checked={mov.lancaMovtoEntidade}
                        disabled={!inclusao}
                        onChange={(e) => void aplicar('lanca-movto-entidade', mov, { lancaMovtoEntidade: e.target.checked })}
                      />
                    }
                    label="Lança movimento entidade"
                  />
                  <Grid container spacing={2} sx={{ mt: 0.5 }}>
                    <Grid size={{ xs: 12, sm: 4 }}>
                      <SelectEnum
                        label="Tipo entidade"
                        idPai={ENUM_PAI.tipoEntidade}
                        valor={mov.tipoEntidade}
                        required={mov.lancaMovtoEntidade}
                        disabled={!inclusao || !mov.lancaMovtoEntidade}
                        erro={erro('tipoEntidade')}
                        onChange={(v) => mudar({ tipoEntidade: v })}
                      />
                    </Grid>
                    <Grid size={{ xs: 12, sm: 4 }}>
                      {/* comboBoxNaturezaEntidade — sempre somente leitura (FMovimentoCaixaBanco.cs 867-870). */}
                      <SelectEnum
                        label="Natureza entidade"
                        idPai={ENUM_PAI.natureza}
                        valor={mov.idNaturezaEntidade}
                        disabled
                        erro={erro('idNaturezaEntidade')}
                      />
                    </Grid>
                  </Grid>
                </Paper>
              </Grid>
              <Grid size={{ xs: 12, sm: 8 }}>
                {/* UI-M06 — com movimento de entidade, a busca filtra pelo papel do tipo. */}
                <Lookup tipo="entidade"
                  label="Entidade"
                  endpoint={`entidade:${mov.lancaMovtoEntidade ? mov.tipoEntidade ?? '' : ''}`}
                  buscar={buscarEntidades(mov.lancaMovtoEntidade ? PAPEL_POR_TIPO_ENTIDADE[mov.tipoEntidade ?? 0] : undefined)}
                  value={mov.idEntidade || null}
                  required={mov.lancaMovtoEntidade}
                  disabled={entidadeTravada}
                  error={Boolean(erro('idEntidade'))}
                  helperText={erro('idEntidade')}
                  onChange={(id) => mudar({ idEntidade: id })}
                />
              </Grid>
            </Grid>
          )}

          {abaAtual === 'cheque' && (
            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 4 }}>
                <Leitura label="Número" valor={cheque?.cheque ?? ''} />
              </Grid>
              <Grid size={{ xs: 12, sm: 4 }}>
                <Leitura label="Vencimento" valor={formatarData(cheque?.dataVencimento)} />
              </Grid>
              <Grid size={{ xs: 12, sm: 4 }}>
                <Leitura label="Nominal" valor={cheque?.nominal ?? ''} />
              </Grid>
            </Grid>
          )}

          {abaAtual === 'complemento' && (
            <Stack spacing={2}>
              <Evento titulo="Dados inclusão" usuario={record.idUsuarioInclusao} data={record.dataInclusao} hora={record.horaInclusao} />
              <Evento
                titulo="Conciliação executada"
                usuario={record.idUsuarioEfetivacaoConciliacao}
                data={record.dataEfetivacaoConciliacao}
                hora={record.horaEfetivacaoConciliacao}
              />
              <Evento
                titulo="Desconciliação executada"
                usuario={record.idUsuarioDesconciliacao}
                data={record.dataDesconciliacao}
                hora={record.horaDesconciliacao}
              />
              {record.idProcessoOrigemTransacao === PROCESSO_ORIGEM.TransacaoFilial && (
                <Box sx={{ maxWidth: 320 }}>
                  <Leitura label="Id transação filial" valor={record.idOrigemTransacao ?? ''} />
                </Box>
              )}
            </Stack>
          )}
        </CardContent>
      </Card>
    </Box>
  );
};
