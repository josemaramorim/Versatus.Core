import React, { useEffect, useState } from 'react';
import {
  Alert, Box, Button, Checkbox, DialogActions, DialogContent, DialogTitle, FormControl, FormControlLabel,
  Grid, IconButton, InputLabel, MenuItem, Select, TextField, Tooltip,
} from '@mui/material';
import { DialogoResponsivo } from '../../../../components/common/DialogoResponsivo';
import AddIcon from '@mui/icons-material/Add';
import { Lookup } from '../../../../components/common/Lookup';
import { CEPMask } from '../../../../components/common/TextMasks';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import {
  cadastroRapidoDoServidor, comBairro, enderecoComCidadeNova, TOOLTIP_NOVA_CIDADE, TOOLTIP_NOVO_BAIRRO,
  type ICadastroRapido, type IResultadoCadastroRapido, type ModoCadastroRapido,
} from '../cadastroRapido';
import { TIPOS_ENDERECO } from '../enderecoTipo';
import { CadastroCidadeBairroDialogo } from './CadastroCidadeBairroDialogo';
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
  const [rapido, setRapido] = useState<{ modo: ModoCadastroRapido; inicial: ICadastroRapido } | null>(null);

  useEffect(() => {
    if (aberto) {
      setE(inicial);
      setErros([]);
      setAviso(null);
      setCepAnterior(soDigitos(inicial.cep));
    }
  }, [aberto, inicial]);

  const sugerir = async (atual: IEndereco, trocou: 'cep' | 'cidade', depois: (x: IEndereco) => IEndereco = (x) => x) => {
    const r = await fetch(buildApiEndpoint(`/api/Entidade/endereco/sugestao?${querySugestao(atual, trocou)}`), {
      headers: getApiHeaders(),
    }).catch(() => null);
    setE(depois(r?.ok ? aplicarSugestao(atual, await r.json()) : atual));
  };

  // RV-38a2 — OP-CR-01/02: abre o cadastro rápido com os valores iniciais do servidor (CR-D2).
  const abrirCadastroRapido = async (modo: ModoCadastroRapido) => {
    const q = new URLSearchParams({ modo });
    if (e.idCidade) q.set('idCidade', String(e.idCidade));
    const r = await fetch(buildApiEndpoint(`/api/Cidade/cadastro-rapido?${q}`), { headers: getApiHeaders() }).catch(() => null);
    if (!r) {
      setErros(['Não foi possível falar com o servidor.']);
      return;
    }
    const corpo = await r.json().catch(() => null);
    if (!r.ok) {
      setErros([corpo?.message ?? `Erro (${r.status}).`]);
      return;
    }
    setErros([]);
    setRapido({ modo, inicial: cadastroRapidoDoServidor(corpo) });
  };

  // OP-CR-04: o endereço recebe a cidade nova (CEP recarregado, OP-EN-04) e o bairro novo.
  const aoGravarRapido = (res: IResultadoCadastroRapido) => {
    setRapido(null);
    if (res.cidade) {
      const novo = enderecoComCidadeNova(e, res.cidade);
      setE(novo);
      void sugerir(novo, 'cidade', (x) => comBairro(x, res.bairro));
    } else {
      setE(comBairro(e, res.bairro));
    }
  };

  const botaoNovo = (modo: ModoCadastroRapido, titulo: string) => (
    <Tooltip title={titulo}>
      <span>
        <IconButton size="small" aria-label={titulo} onClick={() => void abrirCadastroRapido(modo)} sx={{ mt: 0.5 }}>
          <AddIcon fontSize="small" />
        </IconButton>
      </span>
    </Tooltip>
  );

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
    <DialogoResponsivo open={aberto} onClose={onCancelar} maxWidth="md" fullWidth>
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
              <Box sx={{ display: 'flex', alignItems: 'flex-start' }}>
                <Lookup
                  tipo="cidade" label="Cidade" required value={e.idCidade}
                  onChange={(id, item) => {
                    const novo = trocarCidade(e, id, item?.descricao ?? '');
                    setE(novo);
                    if (id) void sugerir(novo, 'cidade'); // OP-EN-04
                  }}
                />
                {botaoNovo('cidade', TOOLTIP_NOVA_CIDADE)}
              </Box>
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
              <Box sx={{ display: 'flex', alignItems: 'flex-start' }}>
                <Lookup
                  tipo="bairro" label="Bairro" disabled={travado || !e.idCidade} value={e.idBairro}
                  endpoint={e.idCidade ? `/api/Bairro/lookup?idCidade=${e.idCidade}` : undefined}
                  onChange={(id, item) => setE({ ...e, idBairro: id, bairro: item?.descricao ?? '' })}
                />
                {botaoNovo('bairro', TOOLTIP_NOVO_BAIRRO)}
              </Box>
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
      {rapido && (
        <CadastroCidadeBairroDialogo modo={rapido.modo} inicial={rapido.inicial} onConfirmar={aoGravarRapido} onCancelar={() => setRapido(null)} />
      )}
      <DialogActions>
        <Button onClick={onCancelar}>Cancelar</Button>
        <Button variant="contained" onClick={confirmar}>Confirmar</Button>
      </DialogActions>
    </DialogoResponsivo>
  );
};
