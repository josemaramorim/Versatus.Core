// Papel Cliente, parte 2 — as cinco grades — docs/spec_entidade_cliente_parte2.md v1.0 (CL2-D2: grade com diálogo,
// como os telefones e contatos da Entidade). As listas ficam em `cliente.*` e vão com a Entidade ao salvar.
// Parte 3 — aba Filial (FiliaisGrade) — docs/spec_entidade_cliente_parte3.md v1.0.
import React, { useState } from 'react';
import {
  Alert, Box, Button, Checkbox, DialogActions, DialogContent, DialogTitle, FormControl, FormControlLabel, Grid, InputLabel,
  MenuItem, Paper, Select, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography,
} from '@mui/material';
import { useFormContext } from 'react-hook-form';
import { DialogoResponsivo } from '../../../../components/common/DialogoResponsivo';
import { Lookup } from '../../../../components/common/Lookup';
import { CPFMask } from '../../../../components/common/TextMasks';
import { useEnumOptions, type EnumOption } from '../../../../hooks/useEnums';
import { useParametroBool } from '../../../../hooks/useParametro';
import type { IEntidadeForm } from '../types';
import { deveLimparCpfCnpj } from '../cpfCnpj';
import { digitos, formatarCpf, formatarData } from '../telefonesContatos';
import {
  GRUPO_GRAU_PARENTE, GRUPO_SITUACAO_BEM, GRUPO_TIPO_CARTAO, GRUPO_TIPO_PARENTE, GRUPO_TIPO_REFERENCIA,
  bemVazio, cartaoVazio, filialVazia, motivoNaoExcluirFilial, parenteVazio, referenciaVazia, socioVazio, validarBem,
  validarCartao, validarFilial, validarParente, validarReferencia, validarSocio,
  type IBem, type ICartao, type IClienteListas, type IFilialCliente, type IParente, type IReferencia, type ISocio,
} from '../clienteListas';

const rotulo = (opcoes: EnumOption[], codigo: number | null) =>
  codigo == null ? '' : opcoes.find((o) => o.value === codigo)?.label ?? String(codigo);
const moeda = (v: number | null) => (v == null ? '' : v.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }));
const numeroOuNulo = (v: string) => (v === '' ? null : Number(v));

// ── Campos dos diálogos ──

/** Regra 19: a lista vem do GLOTIPOENUMERADO (useEnumOptions). */
const EnumCampo: React.FC<{ label: string; opcoes: EnumOption[]; value: number | null; onChange: (v: number | null) => void }> = ({
  label, opcoes, value, onChange,
}) => (
  <FormControl fullWidth size="small" required>
    <InputLabel>{label}</InputLabel>
    <Select label={label} value={opcoes.some((o) => o.value === value) ? value : ''}
      onChange={(e) => onChange(e.target.value === '' ? null : Number(e.target.value))}>
      {opcoes.map((o) => <MenuItem key={o.value} value={o.value}>{o.label}</MenuItem>)}
    </Select>
  </FormControl>
);

export const Dialogo: React.FC<{ titulo: string; erros: string[]; onConfirmar: () => void; onCancelar: () => void; children: React.ReactNode }> = ({
  titulo, erros, onConfirmar, onCancelar, children,
}) => (
  <DialogoResponsivo open onClose={onCancelar} maxWidth="md" fullWidth>
    <DialogTitle>{titulo}</DialogTitle>
    <DialogContent>
      {erros.length > 0 && <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>{erros.join('\n')}</Alert>}
      <Grid container spacing={2} sx={{ mt: 0.5 }}>{children}</Grid>
    </DialogContent>
    <DialogActions>
      <Button onClick={onCancelar}>Cancelar</Button>
      <Button variant="contained" onClick={onConfirmar}>Confirmar</Button>
    </DialogActions>
  </DialogoResponsivo>
);

export interface PropsDialogo<T> { inicial: T; outros: T[]; onConfirmar: (v: T) => void; onCancelar: () => void }

/** Diálogo "Cartão" — §3.1. */
const CartaoDialogo: React.FC<PropsDialogo<ICartao>> = ({ inicial, outros, onConfirmar, onCancelar }) => {
  const [c, setC] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const tipos = useEnumOptions(GRUPO_TIPO_CARTAO).options;
  const confirmar = () => {
    const e = validarCartao(c, outros);
    setErros(e);
    if (e.length === 0) onConfirmar({ ...c, nome: c.nome.trim() });
  };
  return (
    <Dialogo titulo="Cartão" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={{ xs: 12, sm: 4 }}><EnumCampo label="Tipo" opcoes={tipos} value={c.tipoCartao} onChange={(v) => setC({ ...c, tipoCartao: v })} /></Grid>
      <Grid size={{ xs: 12, sm: 8 }}>
        <TextField label="Nome" size="small" fullWidth required value={c.nome} slotProps={{ htmlInput: { maxLength: 30 } }}
          onChange={(e) => setC({ ...c, nome: e.target.value })} />
      </Grid>
    </Dialogo>
  );
};

/** Diálogo "Referência" — §3.2. */
const ReferenciaDialogo: React.FC<PropsDialogo<IReferencia>> = ({ inicial, onConfirmar, onCancelar }) => {
  const [r, setR] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const tipos = useEnumOptions(GRUPO_TIPO_REFERENCIA).options;
  const confirmar = () => {
    const e = validarReferencia(r, new Date());
    setErros(e);
    if (e.length === 0) onConfirmar({ ...r, nome: r.nome.trim() });
  };
  return (
    <Dialogo titulo="Referência" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={{ xs: 12, sm: 4 }}><EnumCampo label="Tipo" opcoes={tipos} value={r.tipoReferencia} onChange={(v) => setR({ ...r, tipoReferencia: v })} /></Grid>
      <Grid size={{ xs: 12, sm: 8 }}>
        <TextField label="Nome" size="small" fullWidth required value={r.nome} slotProps={{ htmlInput: { maxLength: 50 } }}
          onChange={(e) => setR({ ...r, nome: e.target.value })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <TextField label="Telefone" size="small" fullWidth value={r.telefone} onChange={(e) => setR({ ...r, telefone: digitos(e.target.value, 30) })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <TextField label="Data cadastro" type="date" size="small" fullWidth value={r.dataCadastro} slotProps={{ inputLabel: { shrink: true } }}
          onChange={(e) => setR({ ...r, dataCadastro: e.target.value })} />
      </Grid>
      <Grid size={12}>
        <TextField label="Observação" size="small" fullWidth multiline minRows={3} value={r.observacao}
          onChange={(e) => setR({ ...r, observacao: e.target.value })} />
      </Grid>
    </Dialogo>
  );
};

/** Diálogo "Bem" — §3.3. O tipo de bem é FK de cadastro: Lookup (Regra 20). */
const BemDialogo: React.FC<PropsDialogo<IBem>> = ({ inicial, onConfirmar, onCancelar }) => {
  const [b, setB] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const situacoes = useEnumOptions(GRUPO_SITUACAO_BEM).options;
  const confirmar = () => {
    const e = validarBem(b);
    setErros(e);
    if (e.length === 0) onConfirmar({ ...b, descricao: b.descricao.trim() });
  };
  return (
    <Dialogo titulo="Bem" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={{ xs: 12, sm: 6 }}>
        <Lookup tipo="tipoBem" label="Tipo de bem" required value={b.idTipoBem}
          onChange={(id, item) => setB({ ...b, idTipoBem: id as number | null, tipoBem: item?.descricao ?? '' })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <TextField label="Descrição" size="small" fullWidth required value={b.descricao} slotProps={{ htmlInput: { maxLength: 50 } }}
          onChange={(e) => setB({ ...b, descricao: e.target.value })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 6 }}><EnumCampo label="Situação" opcoes={situacoes} value={b.situacaoBem} onChange={(v) => setB({ ...b, situacaoBem: v })} /></Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <TextField label="Valor" type="number" size="small" fullWidth value={b.valor ?? ''} slotProps={{ htmlInput: { min: 0, step: '0.01' } }}
          onChange={(e) => setB({ ...b, valor: numeroOuNulo(e.target.value) })} />
      </Grid>
      <Grid size={12}>
        <TextField label="Observação" size="small" fullWidth multiline minRows={3} value={b.observacao}
          onChange={(e) => setB({ ...b, observacao: e.target.value })} />
      </Grid>
    </Dialogo>
  );
};

/** Diálogo "Parente" — §3.4. */
const ParenteDialogo: React.FC<PropsDialogo<IParente>> = ({ inicial, onConfirmar, onCancelar }) => {
  const [p, setP] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const tipos = useEnumOptions(GRUPO_TIPO_PARENTE).options;
  const graus = useEnumOptions(GRUPO_GRAU_PARENTE).options;
  const confirmar = () => {
    const e = validarParente(p, new Date());
    setErros(e);
    if (e.length === 0) onConfirmar({ ...p, nome: p.nome.trim() });
  };
  return (
    <Dialogo titulo="Parente" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={{ xs: 12, sm: 3 }}><EnumCampo label="Tipo" opcoes={tipos} value={p.tipoParente} onChange={(v) => setP({ ...p, tipoParente: v })} /></Grid>
      <Grid size={{ xs: 12, sm: 3 }}><EnumCampo label="Grau" opcoes={graus} value={p.grauParente} onChange={(v) => setP({ ...p, grauParente: v })} /></Grid>
      <Grid size={{ xs: 12, sm: 6 }}>
        <TextField label="Nome" size="small" fullWidth required value={p.nome} slotProps={{ htmlInput: { maxLength: 50 } }}
          onChange={(e) => setP({ ...p, nome: e.target.value })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <TextField label="Data nascimento" type="date" size="small" fullWidth value={p.dataNascimento} slotProps={{ inputLabel: { shrink: true } }}
          onChange={(e) => setP({ ...p, dataNascimento: e.target.value })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <TextField label="Telefone" size="small" fullWidth value={p.telefone} onChange={(e) => setP({ ...p, telefone: digitos(e.target.value, 30) })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <TextField label="Renda" type="number" size="small" fullWidth value={p.renda ?? ''} slotProps={{ htmlInput: { step: '0.01' } }}
          onChange={(e) => setP({ ...p, renda: numeroOuNulo(e.target.value) })} />
      </Grid>
      <Grid size={12}>
        <TextField label="Observação" size="small" fullWidth multiline minRows={3} value={p.observacao}
          onChange={(e) => setP({ ...p, observacao: e.target.value })} />
      </Grid>
    </Dialogo>
  );
};

/** Diálogo "Sócio" — §3.5. CPF inválido com AceitaCnpjCpfInvalido ligado: pergunta ao sair do campo (VAL-CS-04). */
const SocioDialogo: React.FC<PropsDialogo<ISocio>> = ({ inicial, outros, onConfirmar, onCancelar }) => {
  const [s, setS] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const aceitaCpfInvalido = useParametroBool('ACEITACNPJCPFINVALIDO');
  const conferirCpf = () => {
    if (deveLimparCpfCnpj(s.cpf, aceitaCpfInvalido, (q) => window.confirm(q))) setS({ ...s, cpf: '' });
  };
  const confirmar = () => {
    const e = validarSocio(s, outros, aceitaCpfInvalido, new Date());
    setErros(e);
    if (e.length === 0) onConfirmar({ ...s, nome: s.nome.trim() });
  };
  return (
    <Dialogo titulo="Sócio" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={{ xs: 12, sm: 8 }}>
        <TextField label="Nome" size="small" fullWidth required value={s.nome} slotProps={{ htmlInput: { maxLength: 50 } }}
          onChange={(e) => setS({ ...s, nome: e.target.value })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <TextField label="CPF" size="small" fullWidth value={s.cpf} onBlur={conferirCpf} onChange={(e) => setS({ ...s, cpf: e.target.value })}
          slotProps={{ input: { inputComponent: CPFMask as any } }} />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <TextField label="RG" size="small" fullWidth value={s.rg} slotProps={{ htmlInput: { maxLength: 30 } }}
          onChange={(e) => setS({ ...s, rg: e.target.value })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <TextField label="Data nascimento" type="date" size="small" fullWidth value={s.dataNascimento} slotProps={{ inputLabel: { shrink: true } }}
          onChange={(e) => setS({ ...s, dataNascimento: e.target.value })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 4 }}>
        <TextField label="% participação" type="number" size="small" fullWidth value={s.participacao ?? ''}
          slotProps={{ htmlInput: { min: 0, max: 100, step: '0.0001' } }} onChange={(e) => setS({ ...s, participacao: numeroOuNulo(e.target.value) })} />
      </Grid>
      <Grid size={{ xs: 6, sm: 3 }}>
        <FormControlLabel control={<Checkbox checked={s.assina} onChange={(e) => setS({ ...s, assina: e.target.checked })} />} label="Assina" />
      </Grid>
      <Grid size={{ xs: 6, sm: 3 }}>
        <FormControlLabel control={<Checkbox checked={s.ativo} onChange={(e) => setS({ ...s, ativo: e.target.checked })} />} label="Ativo" />
      </Grid>
    </Dialogo>
  );
};

/** Diálogo "Filial" — parte 3. A filial é FK sem cadastro (PX-09): Lookup sem botão Info; travada numa linha gravada (VAL-CF-02). */
const FilialDialogo: React.FC<PropsDialogo<IFilialCliente>> = ({ inicial, outros, onConfirmar, onCancelar }) => {
  const [f, setF] = useState(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const confirmar = () => {
    const e = validarFilial(f, outros, inicial);
    setErros(e);
    if (e.length === 0) onConfirmar(f);
  };
  return (
    <Dialogo titulo="Filial" erros={erros} onConfirmar={confirmar} onCancelar={onCancelar}>
      <Grid size={{ xs: 12, sm: 9 }}>
        <Lookup tipo="filial" label="Filial" required value={f.idFilial} disabled={inicial.gravada}
          onChange={(id, item) => setF({ ...f, idFilial: id as number | null, nomeFilial: item?.descricao ?? '' })} />
      </Grid>
      <Grid size={{ xs: 12, sm: 3 }}>
        <FormControlLabel label="Ativo" control={<Checkbox checked={f.ativo} onChange={(e) => setF({ ...f, ativo: e.target.checked })} />} />
      </Grid>
    </Dialogo>
  );
};

// ── Grade genérica: Incluir / Editar / Excluir, duplo clique edita ──

export interface Coluna<T> { titulo: string; valor: (linha: T) => React.ReactNode }

export function ListaGrade<T>({ campo, caminho, titulo, item, colunas, vazio, Editor, isBrowse, podeExcluir }: {
  campo?: keyof IClienteListas;
  /** Caminho completo da lista no formulário (padrão: `cliente.<campo>`); usado pelas grades do Fornecedor. */
  caminho?: string;
  titulo: string;
  item: string;
  colunas: Coluna<T>[];
  vazio: () => T;
  Editor: React.FC<PropsDialogo<T>>;
  isBrowse: boolean;
  /** Motivo para não excluir a linha (null = pode). */
  podeExcluir?: (linha: T) => string | null;
}) {
  const { watch, setValue } = useFormContext<IEntidadeForm>();
  const path = caminho ?? `cliente.${String(campo)}`;
  const linhas = ((watch(path as any) as T[] | undefined) ?? []);
  const [selecionado, setSelecionado] = useState<number | null>(null);
  const [edicao, setEdicao] = useState<{ indice: number | null; valor: T } | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);

  const gravar = (nova: T[]) => setValue(path as any, nova as any, { shouldDirty: true });
  const editar = (i: number | null) => {
    if (i == null || !linhas[i]) {
      setAviso(`Deve ser selecionado um ${item} para ser editado.`);
      return;
    }
    setAviso(null);
    setEdicao({ indice: i, valor: linhas[i] });
  };
  const excluir = () => {
    if (selecionado == null || !linhas[selecionado]) return;
    const motivo = podeExcluir?.(linhas[selecionado]) ?? null;
    if (motivo) {
      setAviso(motivo);
      return;
    }
    gravar(linhas.filter((_, i) => i !== selecionado));
    setSelecionado(null);
  };
  const confirmar = (v: T) => {
    gravar(edicao?.indice == null ? [...linhas, v] : linhas.map((l, i) => (i === edicao.indice ? v : l)));
    setEdicao(null);
  };

  return (
    <Box>
      <Stack direction="row" spacing={1} sx={{ mb: 1, alignItems: 'center' }}>
        <Typography variant="subtitle2" sx={{ flexGrow: 1 }}>{titulo}</Typography>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => setEdicao({ indice: null, valor: vazio() })}>Incluir</Button>
        <Button size="small" variant="outlined" disabled={isBrowse} onClick={() => editar(selecionado)}>Editar</Button>
        <Button size="small" variant="outlined" color="error" disabled={isBrowse || selecionado == null} onClick={excluir}>Excluir</Button>
      </Stack>
      {aviso && <Alert severity="warning" sx={{ mb: 1 }} onClose={() => setAviso(null)}>{aviso}</Alert>}
      <TableContainer component={Paper} variant="outlined">
        <Table size="small">
          <TableHead>
            <TableRow>{colunas.map((c) => <TableCell key={c.titulo}>{c.titulo}</TableCell>)}</TableRow>
          </TableHead>
          <TableBody>
            {linhas.length === 0 && <TableRow><TableCell colSpan={colunas.length}>Nenhum registro.</TableCell></TableRow>}
            {linhas.map((l, i) => (
              <TableRow key={i} hover selected={selecionado === i} sx={{ cursor: 'pointer' }}
                onClick={() => setSelecionado(i)} onDoubleClick={() => !isBrowse && editar(i)}>
                {colunas.map((c) => <TableCell key={c.titulo}>{c.valor(l)}</TableCell>)}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableContainer>
      {edicao && (
        <Editor inicial={edicao.valor} outros={linhas.filter((_, i) => i !== edicao.indice)} onConfirmar={confirmar}
          onCancelar={() => setEdicao(null)} />
      )}
    </Box>
  );
}

// ── As cinco grades (colunas do legado, na ordem do ColunaGrade) ──

export const CartoesGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const tipos = useEnumOptions(GRUPO_TIPO_CARTAO).options;
  return (
    <ListaGrade<ICartao> campo="cartoes" titulo="Cartão" item="cartão" isBrowse={isBrowse} vazio={cartaoVazio} Editor={CartaoDialogo}
      colunas={[{ titulo: 'Tipo', valor: (c) => rotulo(tipos, c.tipoCartao) }, { titulo: 'Nome', valor: (c) => c.nome }]} />
  );
};

export const ReferenciasGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const tipos = useEnumOptions(GRUPO_TIPO_REFERENCIA).options;
  return (
    <ListaGrade<IReferencia> campo="referencias" titulo="Referências" item="referência" isBrowse={isBrowse}
      vazio={() => referenciaVazia(new Date())} Editor={ReferenciaDialogo}
      colunas={[
        { titulo: 'Tipo', valor: (r) => rotulo(tipos, r.tipoReferencia) },
        { titulo: 'Nome', valor: (r) => r.nome },
        { titulo: 'Telefone', valor: (r) => r.telefone },
        { titulo: 'Data cadastro', valor: (r) => formatarData(r.dataCadastro) },
        { titulo: 'Observação', valor: (r) => r.observacao },
      ]} />
  );
};

export const BensGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const situacoes = useEnumOptions(GRUPO_SITUACAO_BEM).options;
  return (
    <ListaGrade<IBem> campo="bens" titulo="Bens e imóveis" item="bem" isBrowse={isBrowse} vazio={bemVazio} Editor={BemDialogo}
      colunas={[
        { titulo: 'Tipo', valor: (b) => b.idTipoBem ?? '' },
        { titulo: 'Descrição tipo', valor: (b) => b.tipoBem },
        { titulo: 'Descrição', valor: (b) => b.descricao },
        { titulo: 'Situação', valor: (b) => rotulo(situacoes, b.situacaoBem) },
        { titulo: 'Valor', valor: (b) => moeda(b.valor) },
        { titulo: 'Observação', valor: (b) => b.observacao },
      ]} />
  );
};

export const ParentesGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const tipos = useEnumOptions(GRUPO_TIPO_PARENTE).options;
  const graus = useEnumOptions(GRUPO_GRAU_PARENTE).options;
  return (
    <ListaGrade<IParente> campo="parentes" titulo="Parentes" item="parente" isBrowse={isBrowse} vazio={parenteVazio} Editor={ParenteDialogo}
      colunas={[
        { titulo: 'Tipo', valor: (p) => rotulo(tipos, p.tipoParente) },
        { titulo: 'Grau', valor: (p) => rotulo(graus, p.grauParente) },
        { titulo: 'Nome', valor: (p) => p.nome },
        { titulo: 'Data nascimento', valor: (p) => formatarData(p.dataNascimento) },
        { titulo: 'Telefone', valor: (p) => p.telefone },
        { titulo: 'Renda', valor: (p) => moeda(p.renda) },
        { titulo: 'Observação', valor: (p) => p.observacao },
      ]} />
  );
};

export const SociosGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => (
  <ListaGrade<ISocio> campo="socios" titulo="Sócios" item="sócio" isBrowse={isBrowse} vazio={socioVazio} Editor={SocioDialogo}
    colunas={[
      { titulo: 'Nome', valor: (s) => s.nome },
      { titulo: 'CPF', valor: (s) => formatarCpf(s.cpf) },
      { titulo: 'RG', valor: (s) => s.rg },
      { titulo: 'Data nascimento', valor: (s) => formatarData(s.dataNascimento) },
      { titulo: '% participação', valor: (s) => (s.participacao == null ? '' : s.participacao.toLocaleString('pt-BR')) },
      { titulo: 'Assina', valor: (s) => (s.assina ? 'Sim' : 'Não') },
      { titulo: 'Ativo', valor: (s) => (s.ativo ? 'Sim' : 'Não') },
    ]} />
);

/** Parte 3 — "Lista de filial onde o cliente está disponível" (gridFormEditorFilial: Filial · Descrição · Ativo). */
export const FiliaisGrade: React.FC<{ isBrowse: boolean }> = ({ isBrowse }) => {
  const { watch } = useFormContext<IEntidadeForm>();
  const filiaisUsuario = (watch('cliente.filiaisUsuario' as any) as number[] | undefined) ?? [];
  const idUsuario = (watch('cliente.idUsuarioLogado' as any) as number | undefined) ?? 0;
  return (
    <ListaGrade<IFilialCliente> campo="filiais" titulo="Lista de filial onde o cliente está disponível" item="filial"
      isBrowse={isBrowse} vazio={filialVazia} Editor={FilialDialogo}
      podeExcluir={(f) => motivoNaoExcluirFilial(f, filiaisUsuario, idUsuario)}
      colunas={[
        { titulo: 'Filial', valor: (f) => f.idFilial ?? '' },
        { titulo: 'Descrição', valor: (f) => f.nomeFilial },
        { titulo: 'Ativo', valor: (f) => (f.ativo ? 'Sim' : 'Não') },
      ]} />
  );
};
