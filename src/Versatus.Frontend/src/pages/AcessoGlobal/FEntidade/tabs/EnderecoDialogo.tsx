import React, { useEffect, useState } from 'react';
import {
  Alert, Box, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, FormControl, FormControlLabel,
  Grid, InputLabel, MenuItem, Select, TextField,
} from '@mui/material';
import { Lookup } from '../../../../components/common/Lookup';
import { CEPMask } from '../../../../components/common/TextMasks';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import { TIPOS_ENDERECO } from '../enderecoTipo';
import {
  aplicarSugestao, logradouroTravado, mostraPadrao, querySugestao, soDigitos, trocarCidade, trocarTipo, validarEndereco,
  type IEndereco,
} from '../enderecos';

interface IEnderecoDialogoProps {
  aberto: boolean;
  /** O endereço em edição (cópia). Cancelar descarta (OP-EN-07). */
  inicial: IEndereco;
  /** Valor do parâmetro AcaoBairroEntidade. */
  parametroBairro: string | null;
  onConfirmar: (e: IEndereco) => void;
  onCancelar: () => void;
}

/** Diálogo "Endereço" (FEntidadeEndereco + EnderecoEditor) — spec_entidade_enderecos §3.1 e §6. */
export const EnderecoDialogo: React.FC<IEnderecoDialogoProps> = ({ aberto, inicial, parametroBairro, onConfirmar, onCancelar }) => {
  const [e, setE] = useState<IEndereco>(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const [aviso, setAviso] = useState<string | null>(null);
  const [cepAnterior, setCepAnterior] = useState(soDigitos(inicial.cep));

  useEffect(() => {
    if (aberto) {
      setE(inicial);
      setErros([]);
      setAviso(null);
      setCepAnterior(soDigitos(inicial.cep));
    }
  }, [aberto, inicial]);

  const sugerir = async (atual: IEndereco, trocou: 'cep' | 'cidade') => {
    const r = await fetch(buildApiEndpoint(`/api/Entidade/endereco/sugestao?${querySugestao(atual, trocou)}`), {
      headers: getApiHeaders(),
    }).catch(() => null);
    if (r?.ok) setE(aplicarSugestao(atual, await r.json()));
  };

  // OP-EN-03: ao sair do CEP alterado (não vazio)
  const sairDoCep = () => {
    const cep = soDigitos(e.cep);
    if (cep !== cepAnterior) {
      setCepAnterior(cep);
      if (cep !== '') void sugerir(e, 'cep');
    }
  };

  const travado = logradouroTravado(e);
  const campo = (k: keyof IEndereco) => (ev: React.ChangeEvent<HTMLInputElement>) => setE({ ...e, [k]: ev.target.value });

  const confirmar = () => {
    // OP-EN-11: o logradouro vai sem espaços nas pontas
    const final = { ...e, logradouro: (e.logradouro ?? '').trim(), cep: soDigitos(e.cep) };
    const r = validarEndereco(final, parametroBairro);
    setErros(r.erros);
    if (r.erros.length > 0) return;
    if (r.aviso && aviso == null) {
      setAviso(r.aviso); // VAL-EN-04: avisa uma vez; Confirmar de novo aceita
      return;
    }
    onConfirmar(final);
  };

  return (
    <Dialog open={aberto} onClose={onCancelar} maxWidth="md" fullWidth>
      <DialogTitle>Endereço</DialogTitle>
      <DialogContent>
        <Box sx={{ pt: 1 }}>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12, sm: 5 }}>
              <FormControl size="small" fullWidth required>
                <InputLabel>Tipo de endereço</InputLabel>
                <Select label="Tipo de endereço" value={e.tipo} onChange={(ev) => setE(trocarTipo(e, Number(ev.target.value)))}>
                  {TIPOS_ENDERECO.map((t) => (
                    <MenuItem key={t.codigo} value={t.codigo}>{t.descricao}</MenuItem>
                  ))}
                </Select>
              </FormControl>
            </Grid>
            <Grid size={{ xs: 6, sm: 3 }}>
              <FormControlLabel control={<Checkbox checked={e.ativo} onChange={(ev) => setE({ ...e, ativo: ev.target.checked })} />} label="Ativo" />
            </Grid>
            <Grid size={{ xs: 6, sm: 4 }}>
              {mostraPadrao(e) && (
                <FormControlLabel control={<Checkbox checked={e.padrao} onChange={(ev) => setE({ ...e, padrao: ev.target.checked })} />} label="Padrão" />
              )}
            </Grid>

            <Grid size={{ xs: 12, sm: 3 }}>
              <TextField
                label="CEP" size="small" fullWidth required value={e.cep} onChange={campo('cep')} onBlur={sairDoCep}
                slotProps={{ input: { inputComponent: CEPMask as any } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 5 }}>
              <Lookup
                tipo="cidade" label="Cidade" required value={e.idCidade}
                onChange={(id, item) => {
                  const novo = trocarCidade(e, id, item?.descricao ?? '');
                  setE(novo);
                  if (id) void sugerir(novo, 'cidade'); // OP-EN-04
                }}
              />
            </Grid>
            <Grid size={{ xs: 6, sm: 1 }}>
              <TextField label="UF" size="small" fullWidth value={e.uf} disabled />
            </Grid>
            <Grid size={{ xs: 6, sm: 3 }}>
              <TextField label="País" size="small" fullWidth value={e.pais} disabled />
            </Grid>

            <Grid size={{ xs: 12, sm: 4 }}>
              <Lookup
                tipo="tipoLogradouro" label="Tipo de logradouro" required disabled={travado} value={e.idTipoLogradouro}
                onChange={(id, item) => setE({ ...e, idTipoLogradouro: id, tipoLogradouro: item?.descricao ?? '' })}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField label="Logradouro" size="small" fullWidth required disabled={travado} value={e.logradouro}
                onChange={campo('logradouro')} slotProps={{ htmlInput: { maxLength: 60 } }} />
            </Grid>
            <Grid size={{ xs: 12, sm: 2 }}>
              <TextField label="Número" size="small" fullWidth disabled={travado} value={e.numero}
                onChange={(ev) => setE({ ...e, numero: soDigitos(ev.target.value) })} />
            </Grid>

            <Grid size={{ xs: 12, sm: 5 }}>
              <TextField label="Complemento" size="small" fullWidth disabled={travado} value={e.complemento}
                onChange={campo('complemento')} slotProps={{ htmlInput: { maxLength: 60 } }} />
            </Grid>
            <Grid size={{ xs: 12, sm: 4 }}>
              <Lookup
                tipo="bairro" label="Bairro" disabled={travado || !e.idCidade} value={e.idBairro}
                endpoint={e.idCidade ? `/api/Bairro/lookup?idCidade=${e.idCidade}` : undefined}
                onChange={(id, item) => setE({ ...e, idBairro: id, bairro: item?.descricao ?? '' })}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 3 }}>
              <TextField label="Caixa postal" size="small" fullWidth disabled={travado} value={e.caixaPostal}
                onChange={campo('caixaPostal')} slotProps={{ htmlInput: { maxLength: 10 } }} />
            </Grid>
          </Grid>

          {erros.length > 0 && (
            <Alert severity="error" sx={{ mt: 2, whiteSpace: 'pre-line' }}>{erros.join('\n')}</Alert>
          )}
          {aviso && erros.length === 0 && (
            <Alert severity="warning" sx={{ mt: 2 }}>{aviso} Confirme de novo para continuar.</Alert>
          )}
        </Box>
      </DialogContent>
      <DialogActions>
        <Button onClick={onCancelar}>Cancelar</Button>
        <Button variant="contained" onClick={confirmar}>Confirmar</Button>
      </DialogActions>
    </Dialog>
  );
};
