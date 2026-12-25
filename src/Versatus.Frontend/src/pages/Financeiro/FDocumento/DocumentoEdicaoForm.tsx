import React, { useCallback, useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  Checkbox,
  CircularProgress,
  FormControl,
  FormHelperText,
  Grid,
  IconButton,
  InputLabel,
  MenuItem,
  Paper,
  Select,
  Stack,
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
import { Plus, Trash2 } from 'lucide-react';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import { useCurrentTabId, useTabs } from '../../../context/TabsContext';
import { useEnumOptions } from '../../../hooks/useEnums';
import type { CadastroModalMode } from '../../../types/cadastro';
import { LookupField } from '../FCaixaBanco/LookupField';
import type { IItemLookup } from '../FCaixaBanco/LookupField';
import { LOOKUP, useFormasCobranca } from './descricoes';
import {
  MSG_BOLETO,
  editar,
  exigeConfirmacaoBoleto,
  motivoBloqueio,
  novaParcela,
  novoDocumento,
  paraEdicao,
  parametroInt,
  tipoDocumentoSequencial,
} from './edicao';
import type { IDocumentoEdicao } from './edicao';
import { documentoSchema } from './schema';
import { ENUM_PAI, PAGAR_RECEBER, SITUACAO_DOCUMENTO } from './types';
import type { IDocumentoForm } from './types';
import { DocumentoConsulta } from './DocumentoConsulta';
import { CancelarParcelasDialog, ManutencaoDialog } from './DocumentoAcoes';
import { motivoNaoCancelar, motivoNaoManter } from './acoes';
import { DocumentoCadastroConfig } from './DocumentoCadastroConfig';

// Edição do documento — docs/spec_fdocumento.md §5.2–5.5 (E4-T09a2). IDs UI-Dxx / VAL-E4-xx: spec §5/§6.
// Valores padrão, parcelas, tributos e taxa vêm sempre da API (`edicao/*`); a tela só repassa o que o usuário digita.

type Erros = Record<string, string>;

const chave = (path: (string | number)[]) => path.join('.');

/** Busca por id (o LookupField resolve a descrição do valor carregado buscando o próprio id). */
const porId = async (rota: string, texto: string, campoId: string, campoDescricao: string): Promise<IItemLookup[]> => {
  if (!/^\d+$/.test(texto.trim())) return [];
  const r = await fetch(buildApiEndpoint(`${rota}/${texto.trim()}`), { headers: getApiHeaders() });
  if (!r.ok) return [];
  const item = await r.json();
  return item?.[campoId] ? [{ id: item[campoId], descricao: item[campoDescricao] ?? `#${item[campoId]}` }] : [];
};

/** Busca de entidade conforme a ação (UI-D03): cliente, fornecedor ou instituição financeira. */
const buscarEntidades = (pagarReceber: number) => async (texto: string): Promise<IItemLookup[]> => {
  if (pagarReceber === PAGAR_RECEBER.MovimentoCartao) {
    const r = await fetch(buildApiEndpoint(`/api/financeiro/lookups/instituicoes-financeiras?texto=${encodeURIComponent(texto)}`), {
      headers: getApiHeaders(),
    });
    return r.ok ? r.json() : [];
  }
  const papel = pagarReceber === PAGAR_RECEBER.Pagar ? 'isfornecedor' : 'iscliente';
  const params = new URLSearchParams({ page: '1', limit: '20', search: texto, role: papel });
  const [r, exato] = await Promise.all([
    fetch(buildApiEndpoint(`/api/Entidade/paginado?${params.toString()}`), { headers: getApiHeaders() }),
    porId('/api/Entidade', texto, 'idEntidade', 'nome'),
  ]);
  const dados = r.ok ? await r.json() : null;
  const lista: IItemLookup[] = (dados?.items ?? []).map((e: any) => ({ id: e.idEntidade, descricao: e.nome }));
  return [...exato, ...lista.filter((e) => !exato.some((x) => x.id === e.id))];
};

const buscarCondicoes = async (texto: string): Promise<IItemLookup[]> => {
  const params = new URLSearchParams({ page: '1', limit: '20', search: texto });
  const [r, exato] = await Promise.all([
    fetch(buildApiEndpoint(`/api/CondicaoPagamento/paginado?${params.toString()}`), { headers: getApiHeaders() }),
    porId('/api/CondicaoPagamento', texto, 'idCondicaoPagamento', 'descricao'),
  ]);
  const dados = r.ok ? await r.json() : null;
  const lista: IItemLookup[] = (dados?.items ?? []).map((c: any) => ({ id: c.idCondicaoPagamento, descricao: c.descricao }));
  return [...exato, ...lista.filter((c) => !exato.some((x) => x.id === c.id))];
};

const numero = (texto: string): number => {
  const valor = Number(texto.replace(',', '.'));
  return Number.isNaN(valor) ? 0 : valor;
};

/** Campo numérico que só repassa o valor ao sair do campo (como o binder do legado). */
const CampoNumero: React.FC<{
  label: string;
  valor: number | null;
  onConfirmar: (valor: number) => void;
  required?: boolean;
  disabled?: boolean;
  erro?: string;
  size?: 'small' | 'medium';
}> = ({ label, valor, onConfirmar, required, disabled, erro }) => {
  const [texto, setTexto] = useState(valor == null ? '' : String(valor));
  useEffect(() => setTexto(valor == null ? '' : String(valor)), [valor]);
  return (
    <TextField
      label={label}
      value={texto}
      variant="outlined"
      size="small"
      fullWidth
      required={required}
      disabled={disabled}
      error={Boolean(erro)}
      helperText={erro}
      onChange={(e) => setTexto(e.target.value)}
      onBlur={() => {
        const novo = numero(texto);
        if (novo !== (valor ?? 0)) onConfirmar(novo);
      }}
      slotProps={{ htmlInput: { inputMode: 'decimal' } }}
    />
  );
};

const SelectEnum: React.FC<{
  label: string;
  idPai: number;
  valor: number | null;
  onChange: (valor: number) => void;
  required?: boolean;
  disabled?: boolean;
  erro?: string;
}> = ({ label, idPai, valor, onChange, required, disabled, erro }) => {
  const { options } = useEnumOptions(idPai);
  return (
    <FormControl fullWidth size="small" required={required} disabled={disabled} error={Boolean(erro)}>
      <InputLabel>{label}</InputLabel>
      <Select label={label} value={valor || ''} onChange={(e) => onChange(Number(e.target.value))}>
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

export interface IDocumentoEdicaoFormProps {
  mode: CadastroModalMode;
  record: IDocumentoForm;
  onSave: (dados: IDocumentoForm) => void;
}

const configDocumento = new DocumentoCadastroConfig();

export const DocumentoEdicaoForm: React.FC<IDocumentoEdicaoFormProps> = ({ mode, record: recordInicial, onSave }) => {
  const inclusao = mode === 'insert';
  // O registro é recarregado depois de Cancelar ou Manutenção (E4-T09a3), sem fechar a aba.
  const [record, setRecord] = useState(recordInicial);
  useEffect(() => setRecord(recordInicial), [recordInicial]);
  const [dialogo, setDialogo] = useState<'cancelar' | 'manutencao' | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [doc, setDoc] = useState<IDocumentoEdicao | null>(null);
  const [original, setOriginal] = useState<IDocumentoEdicao | null>(null);
  const [erroApi, setErroApi] = useState<string | null>(null);
  const [erros, setErros] = useState<Erros>({});
  const [ocupado, setOcupado] = useState(false);
  const [sequencial, setSequencial] = useState(false);
  const [aba, setAba] = useState('principal');
  const formas = useFormasCobranca();
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  const temMovimento = record.parcelas.some((p) => p.movimentos.length > 0);
  const temBoleto = record.parcelas.some((p) => p.boleto?.boleto);

  // Carga: documento novo (valores padrão do legado + ação padrão) ou o completo lido da API.
  useEffect(() => {
    let ativo = true;
    const iniciar = async () => {
      if (!inclusao) {
        const atual = record.edicao ?? paraEdicao(record);
        if (ativo) {
          setDoc(atual);
          setOriginal(atual);
        }
        return;
      }
      const [indice, portador] = await Promise.all([parametroInt('INDICEECONOMICOPADRAO'), parametroInt('PortadorPadrao')]);
      const base = novoDocumento(indice, portador);
      const r = await editar('acao-padrao', base as unknown as Record<string, unknown>); // UI-D01
      if (!ativo) return;
      const inicial = r.ok ? r.documento : base;
      if (!r.ok) setErroApi(r.mensagem);
      setDoc(inicial);
      setOriginal(inicial);
    };
    void iniciar();
    return () => {
      ativo = false;
    };
  }, [inclusao, record]);

  useEffect(() => {
    let ativo = true;
    void tipoDocumentoSequencial(doc?.idTipoDocumento ?? 0).then((s) => ativo && setSequencial(s));
    return () => {
      ativo = false;
    };
  }, [doc?.idTipoDocumento]);

  const alterado = useMemo(() => JSON.stringify(doc) !== JSON.stringify(original), [doc, original]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  const bloqueio = doc ? motivoBloqueio(doc, temMovimento) : null;

  /** Troca de campo com valor padrão: envia o documento a `edicao/{rota}` e segue com o devolvido. */
  const aplicar = useCallback(
    async (rota: string, base: IDocumentoEdicao, extra: Record<string, unknown> = {}) => {
      setOcupado(true);
      setErroApi(null);
      const r = await editar(rota, { documento: base, ...extra });
      setOcupado(false);
      if (r.ok) setDoc(r.documento);
      else setErroApi(r.mensagem);
    },
    [],
  );

  /** UI-D08 — confirma a perda do boleto antes de mudar valor, condição ou parcelas. */
  const confirmaBoleto = () => !doc || !exigeConfirmacaoBoleto(doc, temBoleto) || window.confirm(MSG_BOLETO);

  const mudar = (parcial: Partial<IDocumentoEdicao>) => setDoc((atual) => (atual ? { ...atual, ...parcial } : atual));

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    if (!doc || bloqueio) return;
    const resultado = documentoSchema(sequencial).safeParse(doc);
    if (!resultado.success) {
      const novos: Erros = {};
      resultado.error.issues.forEach((i) => {
        novos[chave(i.path as (string | number)[])] ??= i.message;
      });
      setErros(novos);
      setErroApi(resultado.error.issues.map((i) => i.message).filter((m, i, l) => l.indexOf(m) === i).join('\n'));
      return;
    }
    setErros({});
    setErroApi(null);
    if (tabId) marcarDirty(tabId, false);
    onSave({ ...record, idDocumento: doc.idDocumento, edicao: doc });
  };

  if (!doc) {
    return (
      <Box sx={{ display: 'flex', justifyContent: 'center', py: 6 }}>
        <CircularProgress />
      </Box>
    );
  }

  const erro = (...path: (string | number)[]) => erros[chave(path)];
  const gravado = doc.idDocumento !== 0;

  /** GET /{id}/completo depois de uma ação gravada. */
  const recarregar = async (mensagem: string) => {
    setDialogo(null);
    setAviso(mensagem);
    const r = await fetch(configDocumento.getDetalheUrl(record.idDocumento)!, { headers: getApiHeaders() });
    if (r.ok) setRecord(configDocumento.mapBackendToForm(await r.json()));
    else setErroApi('Não foi possível recarregar o documento.');
  };

  /** §5.5 — Cancelar e Manutenção: validação de abertura do legado (ValidarDocumento) antes do diálogo. */
  const abrirAcao = (acao: 'cancelar' | 'manutencao') => {
    const motivo = acao === 'cancelar' ? motivoNaoCancelar(record) : motivoNaoManter(record);
    setAviso(null);
    if (motivo) setErroApi(motivo);
    else setDialogo(acao);
  };

  const acoes = gravado && !inclusao && (
    <>
      <Stack direction="row" spacing={1} sx={{ mb: 2, justifyContent: 'flex-end', alignItems: 'center' }}>
        {alterado && (
          <Typography variant="caption" color="text.secondary">
            Grave ou desfaça as alterações antes de cancelar ou fazer a manutenção.
          </Typography>
        )}
        <Button size="small" variant="outlined" disabled={alterado} onClick={() => abrirAcao('manutencao')}>
          Manutenção
        </Button>
        <Button size="small" variant="outlined" color="error" disabled={alterado} onClick={() => abrirAcao('cancelar')}>
          Cancelar parcelas
        </Button>
      </Stack>
      {aviso && (
        <Alert severity="success" sx={{ mb: 2 }} onClose={() => setAviso(null)}>
          {aviso}
        </Alert>
      )}
      {dialogo === 'cancelar' && (
        <CancelarParcelasDialog doc={record} aberto onFechar={() => setDialogo(null)} onConcluido={(m) => void recarregar(m)} />
      )}
      {dialogo === 'manutencao' && (
        <ManutencaoDialog
          doc={record}
          aberto
          tipoSequencial={sequencial}
          onFechar={() => setDialogo(null)}
          onConcluido={(m) => void recarregar(m)}
        />
      )}
    </>
  );
  const alertaErro = erroApi && (
    <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }} onClose={() => setErroApi(null)}>
      {erroApi}
    </Alert>
  );
  const comBotoes = (
    <>
      <button id="crud-submit-btn" type="submit" style={{ display: 'none' }} />
      <button id="crud-reset-btn" type="button" style={{ display: 'none' }} onClick={() => original && setDoc(original)} />
    </>
  );

  // UI-D06 — documento bloqueado: só consulta.
  if (bloqueio) {
    return (
      <Box component="form" onSubmit={enviar}>
        {comBotoes}
        {acoes}
        {alertaErro}
        <Alert severity="warning" sx={{ mb: 2 }}>
          Este documento não pode ser alterado: {bloqueio}.
        </Alert>
        <DocumentoConsulta doc={record} />
      </Box>
    );
  }

  const acaoAtual = doc.pagarReceber;
  const extraAcao = `pagarReceber=${acaoAtual}`;

  const abas = [
    { id: 'principal', titulo: 'Principal' },
    { id: 'parcela', titulo: 'Parcela' },
    { id: 'tributo', titulo: 'Tributo' },
    { id: 'item', titulo: 'Item financeiro' },
    ...(acaoAtual === PAGAR_RECEBER.Receber ? [{ id: 'comissionado', titulo: 'Comissionado' }] : []), // UI-D09
    ...(acaoAtual === PAGAR_RECEBER.MovimentoCartao ? [{ id: 'cartao', titulo: 'Movimento cartão' }] : []), // UI-D10
  ];
  const abaAtual = abas.some((a) => a.id === aba) ? aba : 'principal';

  return (
    <Box component="form" onSubmit={enviar} noValidate>
      {comBotoes}
      {acoes}
      {alertaErro}
      <Card variant="outlined">
        <CardContent>
          <Stack direction="row" spacing={2} sx={{ alignItems: 'center', mb: 2 }}>
            <Tabs value={abaAtual} onChange={(_, v) => setAba(v)} variant="scrollable" sx={{ flex: 1 }}>
              {abas.map((a) => (
                <Tab key={a.id} value={a.id} label={a.titulo} />
              ))}
            </Tabs>
            {ocupado && <CircularProgress size={20} />}
          </Stack>

          {abaAtual === 'principal' && (
            <Grid container spacing={2}>
              <Grid size={{ xs: 12, sm: 4 }}>
                {/* UI-D01 / OP-E1-07 — Ação; trava depois de gravado. */}
                <SelectEnum
                  label="Ação"
                  idPai={ENUM_PAI.pagarReceber}
                  valor={doc.pagarReceber}
                  required
                  disabled={gravado}
                  erro={erro('pagarReceber')}
                  onChange={(v) => void aplicar('pagar-receber', doc, { pagarReceber: v })}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 8 }}>
                {/* UI-D02 — operação filtrada pela ação; trocar aplica os padrões da operação. */}
                <LookupField
                  label="Operação"
                  endpoint={`${LOOKUP.operacoes}?${extraAcao}`}
                  value={doc.idOperacao || null}
                  required
                  disabled={gravado}
                  error={Boolean(erro('idOperacao'))}
                  helperText={erro('idOperacao')}
                  onChange={(id) => void aplicar('operacao', doc, { id: id ?? 0 })}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 8 }}>
                {/* UI-D03 — entidade conforme a ação; trocar aplica condição, itens e comissionado padrão. */}
                <LookupField
                  label="Entidade"
                  endpoint={`entidade:${acaoAtual}`}
                  buscar={buscarEntidades(acaoAtual)}
                  value={doc.idEntidade || null}
                  required
                  disabled={gravado}
                  error={Boolean(erro('idEntidade'))}
                  helperText={erro('idEntidade')}
                  onChange={(id) => void aplicar('entidade', doc, { id: id ?? 0 })}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 4 }}>
                <TextField
                  label="Situação"
                  value={SITUACAO_TEXTO[doc.idSituacao] ?? ''}
                  variant="outlined"
                  size="small"
                  fullWidth
                  slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 5 }}>
                <LookupField
                  label="Tipo"
                  endpoint={`${LOOKUP.tiposDocumento}?${extraAcao}`}
                  value={doc.idTipoDocumento || null}
                  required
                  error={Boolean(erro('idTipoDocumento'))}
                  helperText={erro('idTipoDocumento')}
                  onChange={(id) => mudar({ idTipoDocumento: id ?? 0 })}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 4 }}>
                {/* UI-D04 — tipo sequencial: número só leitura (gerado ao gravar). */}
                <TextField
                  label="Número"
                  value={doc.numeroDocumento}
                  variant="outlined"
                  size="small"
                  fullWidth
                  required={!sequencial}
                  error={Boolean(erro('numeroDocumento'))}
                  helperText={erro('numeroDocumento') ?? (sequencial ? 'Gerado ao gravar (tipo sequencial).' : undefined)}
                  onChange={(e) => mudar({ numeroDocumento: e.target.value })}
                  slotProps={{ input: { readOnly: sequencial }, htmlInput: { maxLength: 20 } }}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 3 }}>
                <TextField
                  label="Emissão"
                  type="date"
                  value={doc.dataEmissao}
                  variant="outlined"
                  size="small"
                  fullWidth
                  required
                  error={Boolean(erro('dataEmissao'))}
                  helperText={erro('dataEmissao')}
                  onChange={(e) => {
                    if (!confirmaBoleto()) return;
                    const novo = { ...doc, dataEmissao: e.target.value };
                    // A emissão é a base dos vencimentos: refaz as parcelas pela condição.
                    if (novo.idCondicaoPagamento) void aplicar('condicao-pagamento', novo, { id: novo.idCondicaoPagamento });
                    else setDoc(novo);
                  }}
                  slotProps={{ inputLabel: { shrink: true } }}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 3 }}>
                <CampoNumero
                  label="Valor total"
                  valor={doc.valor}
                  required
                  onConfirmar={(v) => confirmaBoleto() && void aplicar('valor', doc, { valor: v })}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 3 }}>
                <TextField
                  label="Valor parcelado"
                  value={doc.valorParcelado ?? ''}
                  variant="outlined"
                  size="small"
                  fullWidth
                  slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
                />
              </Grid>
              <Grid size={{ xs: 12, sm: 6 }}>
                <LookupField
                  label="Índice econômico"
                  endpoint={LOOKUP.indices}
                  value={doc.idIndiceEconomico || null}
                  required
                  error={Boolean(erro('idIndiceEconomico'))}
                  helperText={erro('idIndiceEconomico')}
                  onChange={(id) => mudar({ idIndiceEconomico: id ?? 0 })}
                />
              </Grid>
              {/* UI-D05 — número cedente só a pagar. */}
              {acaoAtual === PAGAR_RECEBER.Pagar && (
                <Grid size={{ xs: 12, sm: 6 }}>
                  <TextField
                    label="Número cedente"
                    value={doc.numeroCedente}
                    variant="outlined"
                    size="small"
                    fullWidth
                    onChange={(e) => mudar({ numeroCedente: e.target.value })}
                  />
                </Grid>
              )}
              <Grid size={{ xs: 12 }}>
                <TextField
                  label="Histórico"
                  value={doc.historico}
                  variant="outlined"
                  size="small"
                  fullWidth
                  multiline
                  minRows={3}
                  onChange={(e) => mudar({ historico: e.target.value })}
                />
              </Grid>
            </Grid>
          )}

          {abaAtual === 'parcela' && (
            <AbaParcelaEdicao
              doc={doc}
              formas={formas}
              erro={erro}
              erros={erros}
              confirmaBoleto={confirmaBoleto}
              aplicar={aplicar}
              mudar={mudar}
            />
          )}

          {abaAtual === 'tributo' && (
            <AbaTributoEdicao doc={doc} erro={erro} erros={erros} aplicar={aplicar} />
          )}

          {abaAtual === 'item' && <AbaItemEdicao doc={doc} erros={erros} aplicar={aplicar} setDoc={setDoc} />}

          {abaAtual === 'comissionado' && <AbaComissionadoEdicao doc={doc} erro={erro} erros={erros} setDoc={setDoc} original={original} />}

          {abaAtual === 'cartao' && <AbaCartaoEdicao doc={doc} erro={erro} mudar={mudar} />}
        </CardContent>
      </Card>
    </Box>
  );
};

const SITUACAO_TEXTO: Record<number, string> = {
  [SITUACAO_DOCUMENTO.Aberto]: 'Aberto',
  [SITUACAO_DOCUMENTO.LiquidadoParcial]: 'Liquidado parcial',
  [SITUACAO_DOCUMENTO.Liquidado]: 'Liquidado',
  [SITUACAO_DOCUMENTO.Cancelado]: 'Cancelado',
};

type Aplicar = (rota: string, base: IDocumentoEdicao, extra?: Record<string, unknown>) => Promise<void>;
type ErroDe = (...path: (string | number)[]) => string | undefined;

const ErroGrade: React.FC<{ mensagem?: string }> = ({ mensagem }) =>
  mensagem ? (
    <Alert severity="error" sx={{ mb: 1, whiteSpace: 'pre-line' }}>
      {mensagem}
    </Alert>
  ) : null;

const Grade: React.FC<{ cabecalho: string[]; children: React.ReactNode; vazio: boolean; textoVazio: string }> = ({
  cabecalho,
  children,
  vazio,
  textoVazio,
}) => (
  <TableContainer component={Paper} variant="outlined">
    <Table size="small">
      <TableHead>
        <TableRow>
          {cabecalho.map((c) => (
            <TableCell key={c} sx={{ fontWeight: 600 }}>
              {c}
            </TableCell>
          ))}
        </TableRow>
      </TableHead>
      <TableBody>
        {vazio ? (
          <TableRow>
            <TableCell colSpan={cabecalho.length} align="center" sx={{ color: 'text.secondary', py: 3 }}>
              {textoVazio}
            </TableCell>
          </TableRow>
        ) : (
          children
        )}
      </TableBody>
    </Table>
  </TableContainer>
);

const AbaParcelaEdicao: React.FC<{
  doc: IDocumentoEdicao;
  formas: Record<number, string>;
  erro: ErroDe;
  erros: Erros;
  confirmaBoleto: () => boolean;
  aplicar: Aplicar;
  mudar: (parcial: Partial<IDocumentoEdicao>) => void;
}> = ({ doc, formas, erro, erros, confirmaBoleto, aplicar, mudar }) => {
  const mudarParcela = (indice: number, parcial: Partial<IDocumentoEdicao['parcelas'][number]>) =>
    mudar({ parcelas: doc.parcelas.map((p, i) => (i === indice ? { ...p, ...parcial } : p)) });
  const renumerar = (parcelas: IDocumentoEdicao['parcelas']) => parcelas.map((p, i) => ({ ...p, numeroParcela: i + 1 }));

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
      <Grid container spacing={2}>
        <Grid size={{ xs: 12, sm: 6 }}>
          {/* OP-E1-08 — a condição gera as parcelas (UI-D08: confirma a perda do boleto). */}
          <LookupField
            label="Condição de pagamento"
            endpoint="condicao-pagamento"
            buscar={buscarCondicoes}
            value={doc.idCondicaoPagamento || null}
            required
            error={Boolean(erro('idCondicaoPagamento'))}
            helperText={erro('idCondicaoPagamento')}
            onChange={(id) => confirmaBoleto() && void aplicar('condicao-pagamento', doc, { id: id ?? 0 })}
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 3 }}>
          <LookupField
            label="Portador"
            endpoint={LOOKUP.portadores}
            value={doc.idPortador || null}
            onChange={(id) => mudar({ idPortador: id ?? 0 })}
          />
        </Grid>
        <Grid size={{ xs: 12, sm: 3 }}>
          <FormControl fullWidth size="small">
            <InputLabel>Forma de cobrança</InputLabel>
            <Select
              label="Forma de cobrança"
              value={doc.idFormaCobranca || ''}
              onChange={(e) => mudar({ idFormaCobranca: Number(e.target.value) })}
            >
              {Object.entries(formas).map(([id, descricao]) => (
                <MenuItem key={id} value={Number(id)}>
                  {descricao}
                </MenuItem>
              ))}
            </Select>
          </FormControl>
        </Grid>
      </Grid>
      <ErroGrade mensagem={erros.parcelas} />
      <Grade
        cabecalho={['Nº', 'Vencimento', 'Valor', 'Forma de cobrança', '']}
        vazio={doc.parcelas.length === 0}
        textoVazio="Nenhuma parcela. Informe a condição de pagamento ou inclua as parcelas."
      >
        {doc.parcelas.map((p, i) => (
          <TableRow key={i}>
            <TableCell>{p.numeroParcela}</TableCell>
            <TableCell sx={{ minWidth: 170 }}>
              <TextField
                type="date"
                size="small"
                variant="outlined"
                label="Vencimento"
                value={p.dataVencimento}
                required
                error={Boolean(erro('parcelas', i, 'dataVencimento'))}
                helperText={erro('parcelas', i, 'dataVencimento')}
                onChange={(e) => mudarParcela(i, { dataVencimento: e.target.value })}
                slotProps={{ inputLabel: { shrink: true } }}
              />
            </TableCell>
            <TableCell sx={{ minWidth: 140 }}>
              <CampoNumero label="Valor" valor={p.valor} required onConfirmar={(v) => mudarParcela(i, { valor: v })} />
            </TableCell>
            <TableCell sx={{ minWidth: 180 }}>
              <FormControl fullWidth size="small">
                <InputLabel>Forma de cobrança</InputLabel>
                <Select
                  label="Forma de cobrança"
                  value={p.idFormaCobranca || ''}
                  onChange={(e) => mudarParcela(i, { idFormaCobranca: Number(e.target.value) })}
                >
                  {Object.entries(formas).map(([id, descricao]) => (
                    <MenuItem key={id} value={Number(id)}>
                      {descricao}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
            </TableCell>
            <TableCell align="right">
              <IconButton
                size="small"
                color="error"
                title="Remover parcela"
                onClick={() => confirmaBoleto() && mudar({ parcelas: renumerar(doc.parcelas.filter((_, j) => j !== i)) })}
              >
                <Trash2 size={16} />
              </IconButton>
            </TableCell>
          </TableRow>
        ))}
      </Grade>
      <Box>
        <Button
          size="small"
          startIcon={<Plus size={16} />}
          onClick={() => confirmaBoleto() && mudar({ parcelas: [...doc.parcelas, novaParcela(doc, doc.parcelas.length + 1)] })}
        >
          Incluir parcela
        </Button>
      </Box>
    </Box>
  );
};

const AbaTributoEdicao: React.FC<{
  doc: IDocumentoEdicao;
  erro: ErroDe;
  erros: Erros;
  aplicar: Aplicar;
}> = ({ doc, erro, erros, aplicar }) => {
  const [novo, setNovo] = useState<number | null>(null);
  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
      <ErroGrade mensagem={erros.tributos} />
      <Grade cabecalho={['Tributo', 'Base de cálculo', 'Percentual', 'Valor', '']} vazio={doc.tributos.length === 0} textoVazio="Nenhum tributo.">
        {doc.tributos.map((t, i) => (
          <TableRow key={t.idTributo}>
            <TableCell sx={{ minWidth: 220 }}>
              {/* VAL-E4-15 — o tributo não muda depois de salvo (troca = remover e incluir). */}
              <LookupField label="Tributo" endpoint={LOOKUP.tributos} value={t.idTributo} disabled onChange={() => undefined} />
            </TableCell>
            <TableCell>{t.baseCalculo}</TableCell>
            <TableCell sx={{ minWidth: 120 }}>
              <CampoNumero
                label="Percentual"
                valor={t.percentual}
                erro={erro('tributos', i, 'percentual')}
                onConfirmar={(v) => void aplicar('tributo/percentual', doc, { idTributo: t.idTributo, valor: v })}
              />
            </TableCell>
            <TableCell sx={{ minWidth: 120 }}>
              <CampoNumero
                label="Valor"
                valor={t.valor}
                onConfirmar={(v) => void aplicar('tributo/valor', doc, { idTributo: t.idTributo, valor: v })}
              />
            </TableCell>
            <TableCell align="right">
              <IconButton
                size="small"
                color="error"
                title="Remover tributo"
                onClick={() => void aplicar('tributo/remover', doc, { id: t.idTributo })}
              >
                <Trash2 size={16} />
              </IconButton>
            </TableCell>
          </TableRow>
        ))}
      </Grade>
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center', maxWidth: 520 }}>
        <Box sx={{ flex: 1 }}>
          <LookupField label="Incluir tributo" endpoint={LOOKUP.tributos} value={novo} onChange={(id) => setNovo(id)} />
        </Box>
        <Button
          variant="outlined"
          disabled={!novo}
          onClick={() => {
            if (novo) void aplicar('tributo/adicionar', doc, { id: novo });
            setNovo(null);
          }}
        >
          Incluir
        </Button>
      </Stack>
    </Box>
  );
};

const AbaItemEdicao: React.FC<{
  doc: IDocumentoEdicao;
  erros: Erros;
  aplicar: Aplicar;
  setDoc: React.Dispatch<React.SetStateAction<IDocumentoEdicao | null>>;
}> = ({ doc, erros, aplicar, setDoc }) => {
  const [novo, setNovo] = useState<number | null>(null);
  const aplicarRotulos = useRotulos(ENUM_PAI.aplicar);
  const aplicacaoRotulos = useRotulos(ENUM_PAI.aplicacao);
  const mudarItem = (indice: number, parcial: Partial<IDocumentoEdicao['itensFinanceiros'][number]>) => {
    const itens = doc.itensFinanceiros.map((item, i) => (i === indice ? { ...item, ...parcial } : item));
    const atualizado = { ...doc, itensFinanceiros: itens };
    // OP-E4-15 — no movimento de cartão, o valor do item da taxa acompanha a taxa.
    if (doc.pagarReceber === PAGAR_RECEBER.MovimentoCartao && parcial.valor !== undefined)
      void aplicar('taxa-cartao', atualizado, { id: itens[indice].idItemFinanceiro });
    else setDoc(atualizado);
  };

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
      <ErroGrade mensagem={erros.itensFinanceiros} />
      <Grade
        cabecalho={['Item financeiro', 'Aplicar', 'Onde aplicar', 'Dias', 'Valor', 'Aplicar comissão', '']}
        vazio={doc.itensFinanceiros.length === 0}
        textoVazio="Nenhum item financeiro."
      >
        {doc.itensFinanceiros.map((item, i) => (
          <TableRow key={item.idItemFinanceiro}>
            <TableCell sx={{ minWidth: 220 }}>
              <LookupField label="Item" endpoint={LOOKUP.itensFinanceiros} value={item.idItemFinanceiro} disabled onChange={() => undefined} />
            </TableCell>
            <TableCell>{aplicarRotulos[item.idAplicar] ?? item.idAplicar}</TableCell>
            <TableCell>{aplicacaoRotulos[item.idAplicacao] ?? item.idAplicacao}</TableCell>
            <TableCell sx={{ minWidth: 90 }}>
              <CampoNumero label="Dias" valor={item.dias} onConfirmar={(v) => mudarItem(i, { dias: Math.trunc(v) })} />
            </TableCell>
            <TableCell sx={{ minWidth: 120 }}>
              <CampoNumero label="Valor" valor={item.valor} onConfirmar={(v) => mudarItem(i, { valor: v })} />
            </TableCell>
            <TableCell>
              <Checkbox
                size="small"
                checked={Boolean(item.aplicarComissao)}
                disabled={doc.pagarReceber !== PAGAR_RECEBER.Receber}
                onChange={(e) => mudarItem(i, { aplicarComissao: e.target.checked })}
              />
            </TableCell>
            <TableCell align="right">
              <IconButton
                size="small"
                color="error"
                title="Remover item"
                onClick={() => void aplicar('item-financeiro/remover', doc, { id: item.idItemFinanceiro })}
              >
                <Trash2 size={16} />
              </IconButton>
            </TableCell>
          </TableRow>
        ))}
      </Grade>
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center', maxWidth: 520 }}>
        <Box sx={{ flex: 1 }}>
          <LookupField label="Incluir item financeiro" endpoint={LOOKUP.itensFinanceiros} value={novo} onChange={(id) => setNovo(id)} />
        </Box>
        <Button
          variant="outlined"
          disabled={!novo}
          onClick={() => {
            if (novo) void aplicar('item-financeiro/adicionar', doc, { id: novo });
            setNovo(null);
          }}
        >
          Incluir
        </Button>
      </Stack>
    </Box>
  );
};

const AbaComissionadoEdicao: React.FC<{
  doc: IDocumentoEdicao;
  erro: ErroDe;
  erros: Erros;
  setDoc: React.Dispatch<React.SetStateAction<IDocumentoEdicao | null>>;
  original: IDocumentoEdicao | null;
}> = ({ doc, erro, erros, setDoc, original }) => {
  const [novo, setNovo] = useState<number | null>(null);
  const salvos = new Set(original?.idDocumento ? original.comissionados.map((c) => c.idComissionado) : []);
  const mudarLista = (comissionados: IDocumentoEdicao['comissionados']) => setDoc({ ...doc, comissionados });
  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
      <ErroGrade mensagem={erros.comissionados} />
      <Grade cabecalho={['Comissionado', 'Percentual', '']} vazio={doc.comissionados.length === 0} textoVazio="Nenhum comissionado.">
        {doc.comissionados.map((c, i) => (
          <TableRow key={c.idComissionado}>
            <TableCell sx={{ minWidth: 240 }}>
              {/* VAL-E4-21 — o comissionado não muda depois de salvo. */}
              <LookupField label="Comissionado" endpoint={LOOKUP.comissionados} value={c.idComissionado} disabled onChange={() => undefined} />
            </TableCell>
            <TableCell sx={{ minWidth: 120 }}>
              <CampoNumero
                label="Percentual"
                valor={c.percentual}
                erro={erro('comissionados', i, 'percentual')}
                onConfirmar={(v) => mudarLista(doc.comissionados.map((x, j) => (j === i ? { ...x, percentual: v } : x)))}
              />
            </TableCell>
            <TableCell align="right">
              {/* Excluir comissionado: só com o documento Aberto (o servidor confere a comissão fechada). */}
              <IconButton
                size="small"
                color="error"
                title="Remover comissionado"
                disabled={salvos.has(c.idComissionado) && doc.idSituacao !== SITUACAO_DOCUMENTO.Aberto}
                onClick={() => mudarLista(doc.comissionados.filter((_, j) => j !== i))}
              >
                <Trash2 size={16} />
              </IconButton>
            </TableCell>
          </TableRow>
        ))}
      </Grade>
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center', maxWidth: 520 }}>
        <Box sx={{ flex: 1 }}>
          <LookupField label="Incluir comissionado" endpoint={LOOKUP.comissionados} value={novo} onChange={(id) => setNovo(id)} />
        </Box>
        <Button
          variant="outlined"
          disabled={!novo}
          onClick={() => {
            if (novo) mudarLista([...doc.comissionados, { idComissionado: novo, percentual: 0 }]);
            setNovo(null);
          }}
        >
          Incluir
        </Button>
      </Stack>
    </Box>
  );
};

const AbaCartaoEdicao: React.FC<{
  doc: IDocumentoEdicao;
  erro: ErroDe;
  mudar: (parcial: Partial<IDocumentoEdicao>) => void;
}> = ({ doc, erro, mudar }) => {
  const cartao = doc.cartao ?? { idBandeiraCartao: 0, numeroAutorizacao: '', tipoCartao: 0, taxa: null };
  const mudarCartao = (parcial: Partial<typeof cartao>) => mudar({ cartao: { ...cartao, ...parcial } });
  return (
    <Grid container spacing={2}>
      <Grid size={{ xs: 12, sm: 6 }}>
        <LookupField
          label="Bandeira"
          endpoint={LOOKUP.bandeiras}
          value={cartao.idBandeiraCartao || null}
          required
          error={Boolean(erro('cartao', 'idBandeiraCartao'))}
          helperText={erro('cartao', 'idBandeiraCartao')}
          onChange={(id) => mudarCartao({ idBandeiraCartao: id ?? 0 })}
        />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <TextField
          label="Número de autorização"
          value={cartao.numeroAutorizacao ?? ''}
          variant="outlined"
          size="small"
          fullWidth
          required
          error={Boolean(erro('cartao', 'numeroAutorizacao'))}
          helperText={erro('cartao', 'numeroAutorizacao')}
          onChange={(e) => mudarCartao({ numeroAutorizacao: e.target.value })}
        />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <SelectEnum
          label="Tipo do cartão"
          idPai={ENUM_PAI.tipoCartao}
          valor={cartao.tipoCartao || null}
          required
          erro={erro('cartao', 'tipoCartao')}
          onChange={(v) => mudarCartao({ tipoCartao: v })}
        />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <CampoNumero
          label="Taxa"
          valor={cartao.taxa}
          erro={erro('cartao', 'taxa')}
          onConfirmar={(v) => mudarCartao({ taxa: v })}
        />
      </Grid>
    </Grid>
  );
};

const useRotulos = (idPai: number): Record<number, string> => {
  const { options } = useEnumOptions(idPai);
  return Object.fromEntries(options.map((o) => [o.value, o.label]));
};
