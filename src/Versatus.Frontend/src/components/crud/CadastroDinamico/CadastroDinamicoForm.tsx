import React, { useEffect, useMemo, useState } from 'react';
import { Alert, Box, Card, CardContent, Checkbox, FormControlLabel, Grid, TextField } from '@mui/material';
import { useCurrentTabId, useTabs } from '../../../context/TabsContext';
import type { CadastroModalMode } from '../../../types/cadastro';
import { alterarCampo, chaveEhCampo, editavel, MSG, validarRegistro } from './logica';
import type { ICampoDinamico, IDescricaoCadastroDinamico, RegistroDinamico } from './tipos';

// Formulário do cadastro em grade — docs/spec_cadastro_dinamico.md §2 (FBaseCadastro do legado): campo principal e
// Ativo na primeira linha; os outros campos abaixo, na ordem do FormGrade.

export interface ICadastroDinamicoFormProps {
  descricao: IDescricaoCadastroDinamico;
  mode: CadastroModalMode;
  record: RegistroDinamico;
  onSave: (dados: RegistroDinamico) => void;
}

export const CadastroDinamicoForm: React.FC<ICadastroDinamicoFormProps> = ({ descricao, mode, record, onSave }) => {
  const [dados, setDados] = useState<RegistroDinamico>(record);
  const [erros, setErros] = useState<string[]>([]);
  const { marcarDirty } = useTabs();
  const tabId = useCurrentTabId();

  useEffect(() => setDados(record), [record]);

  const alterado = useMemo(() => JSON.stringify(dados) !== JSON.stringify(record), [dados, record]);
  useEffect(() => {
    if (tabId) marcarDirty(tabId, alterado);
  }, [alterado, tabId, marcarDirty]);

  const trocar = (campo: string, valor: any) => setDados((d) => alterarCampo(descricao, d, campo, valor, mode));

  const enviar = (e: React.FormEvent) => {
    e.preventDefault();
    const mensagens = validarRegistro(descricao, dados, mode);
    setErros(mensagens);
    if (mensagens.length > 0) return;
    if (tabId) marcarDirty(tabId, false);
    onSave(dados);
  };

  const erroDo = (c: ICampoDinamico) =>
    erros.find((m) => m === MSG.obrigatorio(c.titulo) || (c.tamanho && m === MSG.tamanho(c.titulo, c.tamanho)));

  const campo = (c: ICampoDinamico, larguraSm: number) => (
    <Grid key={c.campo} size={{ xs: 12, sm: larguraSm }}>
      {c.tipo === 'booleano' ? (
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
          slotProps={{ htmlInput: c.tamanho ? { maxLength: c.tamanho } : {} }}
        />
      )}
    </Grid>
  );

  const somenteLeitura = mode === 'view' || mode === 'delete';
  const tamanhoSm = (c: ICampoDinamico) => (c.tipo === 'booleano' ? 6 : (c.tamanho ?? 50) <= 5 ? 3 : 6);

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
