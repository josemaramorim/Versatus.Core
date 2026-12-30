import React, { useEffect, useMemo, useState } from 'react';
import { Alert, Box, Card, CardContent, Checkbox, FormControlLabel, Grid, MenuItem, TextField } from '@mui/material';
import { useCurrentTabId, useTabs } from '../../../context/TabsContext';
import type { CadastroModalMode } from '../../../types/cadastro';
import { Lookup } from '../../common/Lookup';
import { alterarCampo, aplicarValor, bloqueado, chaveEhCampo, editavel, mensagemBloqueio, modoEfetivo, MSG, rotuloOpcao, rotulosDaLista, validarRegistro, valoresDaLista, visivelNo } from './logica';
import type { ICampoDinamico, IDescricaoCadastroDinamico, RegistroDinamico } from './tipos';

// Formulário do cadastro em grade — docs/spec_cadastro_dinamico.md §2 (FBaseCadastro do legado): campo principal e
// Ativo na primeira linha; os outros campos abaixo, na ordem do FormGrade.

export interface ICadastroDinamicoFormProps {
  descricao: IDescricaoCadastroDinamico;
  mode: CadastroModalMode;
  record: RegistroDinamico;
  onSave: (dados: RegistroDinamico) => void;
}

export const CadastroDinamicoForm: React.FC<ICadastroDinamicoFormProps> = ({ descricao, mode: modoTela, record, onSave }) => {
  const [dados, setDados] = useState<RegistroDinamico>(record);
  const [erros, setErros] = useState<string[]>([]);
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  useEffect(() => setDados(record), [record]);

  const alterado = useMemo(() => JSON.stringify(dados) !== JSON.stringify(record), [dados, record]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  // Registro travado (E4): o formulário funciona como "só ver".
  const mode = modoEfetivo(descricao, record, modoTela);
  const travado = modoTela === 'edit' && bloqueado(descricao, record);

  // A regra própria pode consultar o servidor (E3): mostra o valor já e aplica o resultado quando chegar.
  const trocar = (campo: string, valor: any) => {
    const r = alterarCampo(descricao, dados, campo, valor, mode);
    if (r instanceof Promise) {
      setDados(aplicarValor(descricao, dados, campo, valor));
      r.then(setDados).catch(() => undefined);
    } else setDados(r);
  };

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    const mensagens = validarRegistro(descricao, dados, modoTela);
    setErros(mensagens);
    if (mensagens.length > 0) return;
    if (tabId) marcarDirty(tabId, false);
    onSave(dados);
  };

  const erroDo = (c: ICampoDinamico) =>
    erros.find((m) => m === MSG.obrigatorio(c.titulo) || (c.tamanho && m === MSG.tamanho(c.titulo, c.tamanho)));

  const campo = (c: ICampoDinamico, larguraSm: number) => !visivelNo(c, dados) ? null : (
    <Grid key={c.campo} size={{ xs: 12, sm: larguraSm }}>
      {c.tipo === 'listaEnumerado' ? (
        <TextField
          select
          label={c.titulo}
          // E9: marca vários valores da lista; o servidor grava um por linha na tabela filha
          value={valoresDaLista(c, dados[c.campo]).map(String)}
          onChange={(e) => {
            const marcados = new Set(([] as string[]).concat(e.target.value as unknown as string[]));
            trocar(c.campo, (c.opcoes ?? []).filter((o) => marcados.has(String(o.valor))).map((o) => o.valor));
          }}
          size="small"
          fullWidth
          required={c.obrigatorio}
          disabled={!editavel(c, mode)}
          error={Boolean(erroDo(c))}
          helperText={erroDo(c)}
          slotProps={{ select: { multiple: true, renderValue: () => rotulosDaLista(c, dados[c.campo]) } }}
        >
          {(c.opcoes ?? []).map((o) => (
            <MenuItem key={String(o.valor)} value={String(o.valor)}>
              <Checkbox size="small" checked={valoresDaLista(c, dados[c.campo]).some((v) => String(v) === String(o.valor))} />
              {o.rotulo}
            </MenuItem>
          ))}
        </TextField>
      ) : c.tipo === 'enumerado' ? (
        <TextField
          select
          label={c.titulo}
          // E5: valor fora das opções aparece vazio (sem o aviso de valor fora da lista do MUI)
          value={rotuloOpcao(c, dados[c.campo]) ? String(dados[c.campo]) : ''}
          onChange={(e) => {
            const o = c.opcoes?.find((x) => String(x.valor) === e.target.value);
            trocar(c.campo, o ? o.valor : null);
          }}
          size="small"
          fullWidth
          required={c.obrigatorio}
          disabled={!editavel(c, mode)}
          error={Boolean(erroDo(c))}
          helperText={erroDo(c)}
        >
          {(c.opcoes ?? []).map((o) => (
            <MenuItem key={String(o.valor)} value={String(o.valor)}>
              {o.rotulo}
            </MenuItem>
          ))}
        </TextField>
      ) : c.tipo === 'fk' && c.lookup ? (
        <Lookup<any>
          tipo={c.lookup}
          label={c.titulo}
          value={dados[c.campo] ?? null}
          onChange={(id) => trocar(c.campo, id)}
          required={c.obrigatorio}
          disabled={!editavel(c, mode)}
          error={Boolean(erroDo(c))}
          helperText={erroDo(c)}
        />
      ) : c.tipo === 'booleano' ? (
        <FormControlLabel
          label={c.titulo}
          disabled={!editavel(c, mode)}
          control={<Checkbox checked={Boolean(dados[c.campo])} onChange={(e) => trocar(c.campo, e.target.checked)} />}
        />
      ) : (
        <TextField
          label={c.titulo}
          value={dados[c.campo] ?? ''}
          onChange={(e) => trocar(c.campo, e.target.value)}
          size="small"
          fullWidth
          required={c.obrigatorio}
          disabled={!editavel(c, mode)}
          error={Boolean(erroDo(c))}
          helperText={erroDo(c)}
          slotProps={{ htmlInput: c.tipo === 'inteiro' ? { inputMode: 'numeric' } : c.tamanho ? { maxLength: c.tamanho } : {} }}
        />
      )}
    </Grid>
  );

  const somenteLeitura = mode === 'view' || mode === 'delete';
  const tamanhoSm = (c: ICampoDinamico) =>
    c.tipo === 'listaEnumerado' ? 12 : c.tipo === 'inteiro' ? 3 : c.tipo !== 'texto' ? 6 : (c.tamanho ?? 50) <= 5 ? 3 : 6;

  return (
    <Box component="form" onSubmit={enviar} noValidate>
      <button id="crud-submit-btn" type="submit" style={{ display: 'none' }} />
      <Card variant="outlined">
        <CardContent>
          {travado && (
            <Alert severity="info" sx={{ mb: 2 }}>
              {mensagemBloqueio(descricao)}
            </Alert>
          )}
          {erros.length > 0 && !travado && (
            <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>
              {erros.join('\n')}
            </Alert>
          )}
          <Grid container spacing={2}>
            {!chaveEhCampo(descricao) && (
              <Grid size={{ xs: 12, sm: 2 }}>
                <TextField
                  label={descricao.tituloId ?? 'Código'}
                  value={dados[descricao.campoId] ?? ''}
                  size="small"
                  fullWidth
                  slotProps={{ input: { readOnly: true }, inputLabel: { shrink: true } }}
                />
              </Grid>
            )}
            {campo(descricao.campoPrincipal, (chaveEhCampo(descricao) ? 2 : 0) + (descricao.temAtivo ? 8 : 10))}
            {descricao.temAtivo && (
              <Grid size={{ xs: 12, sm: 2 }}>
                <FormControlLabel
                  label="Ativo"
                  disabled={somenteLeitura}
                  control={<Checkbox checked={Boolean(dados.ativo)} onChange={(e) => trocar('ativo', e.target.checked)} />}
                />
              </Grid>
            )}
            {descricao.campos.map((c) => campo(c, tamanhoSm(c)))}
          </Grid>
        </CardContent>
      </Card>
    </Box>
  );
};

/** O formulário de uma descrição, no formato do `renderForm`/botão Info do Lookup. */
export const formDaDescricao = (descricao: IDescricaoCadastroDinamico) => {
  const Form: React.FC<{ mode: CadastroModalMode; record: any; onSave: (dados: any) => void }> = (p) => (
    <CadastroDinamicoForm descricao={descricao} {...p} />
  );
  Form.displayName = `CadastroDinamicoForm(${descricao.titulo})`;
  return Form;
};
