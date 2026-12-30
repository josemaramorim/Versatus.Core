import React, { useEffect, useState } from 'react';
import { Alert, Box, Button, DialogActions, DialogContent, DialogTitle, Grid, TextField } from '@mui/material';
import { DialogoResponsivo } from '../../../../components/common/DialogoResponsivo';
import { Lookup } from '../../../../components/common/Lookup';
import { CEPMask } from '../../../../components/common/TextMasks';
import { buildApiEndpoint, getApiHeaders } from '../../../../config/api';
import {
  aplicarTrocaPais, camposDaCidadeTravados, corpoCadastroRapido, resultadoCadastroRapido, tituloCadastroRapido,
  validarCadastroRapido, type ICadastroRapido, type IResultadoCadastroRapido, type ModoCadastroRapido,
} from '../cadastroRapido';

interface ICadastroCidadeBairroDialogoProps {
  modo: ModoCadastroRapido;
  /** Valores iniciais devolvidos por GET api/Cidade/cadastro-rapido (CR-D2). */
  inicial: ICadastroRapido;
  onConfirmar: (r: IResultadoCadastroRapido) => void;
  onCancelar: () => void;
}

const mensagemDeErro = async (r: Response) => {
  const corpo = await r.json().catch(() => null);
  return corpo?.message ?? `Erro ao gravar (${r.status}).`;
};

/** FCadastroBairroCidade — spec_cadastro_bairro_cidade §3.2 e §6. */
export const CadastroCidadeBairroDialogo: React.FC<ICadastroCidadeBairroDialogoProps> = ({ modo, inicial, onConfirmar, onCancelar }) => {
  const [f, setF] = useState<ICadastroRapido>(inicial);
  const [erros, setErros] = useState<string[]>([]);
  const [info, setInfo] = useState<string | null>(null);
  const [gravando, setGravando] = useState(false);
  const travado = camposDaCidadeTravados(modo);

  useEffect(() => setF(inicial), [inicial]);

  // OP-CR-13/14
  const trocarPais = async (idPais: number | null) => {
    const r = await fetch(buildApiEndpoint(`/api/Cidade/cadastro-rapido/troca-pais${idPais ? `?idPais=${idPais}` : ''}`), {
      headers: getApiHeaders(),
    }).catch(() => null);
    const corpo = r?.ok ? await r.json() : null;
    setF((atual) => (corpo ? aplicarTrocaPais(atual, idPais, corpo) : { ...atual, idPais }));
  };

  // VAL-CR-01: informa, sem bloquear
  const trocarUf = async (uf: string | null) => {
    setF((atual) => ({ ...atual, uf }));
    setInfo(null);
    if (!uf) return;
    const q = new URLSearchParams({ uf });
    if (f.idPais) q.set('idPais', String(f.idPais));
    const r = await fetch(buildApiEndpoint(`/api/Cidade/cadastro-rapido/aviso-uf?${q}`), { headers: getApiHeaders() }).catch(() => null);
    if (r?.ok) setInfo((await r.json())?.mensagem ?? null);
  };

  const confirmar = async () => {
    const e = validarCadastroRapido(modo, f);
    setErros(e);
    if (e.length > 0) return;
    setGravando(true);
    try {
      const rota = modo === 'bairro' ? '/api/Bairro' : '/api/Cidade/com-bairro';
      const r = await fetch(buildApiEndpoint(rota), {
        method: 'POST',
        headers: getApiHeaders({ 'Content-Type': 'application/json' }),
        body: JSON.stringify(corpoCadastroRapido(modo, f)),
      });
      if (!r.ok) {
        setErros([await mensagemDeErro(r)]);
        return;
      }
      onConfirmar(resultadoCadastroRapido(modo, await r.json()));
    } catch {
      setErros(['Não foi possível gravar. Verifique a conexão com o servidor.']);
    } finally {
      setGravando(false);
    }
  };

  return (
    <DialogoResponsivo open onClose={onCancelar} maxWidth="sm" fullWidth>
      <DialogTitle>{tituloCadastroRapido(modo)}</DialogTitle>
      <DialogContent>
        <Box sx={{ pt: 1 }}>
          <Grid container spacing={2}>
            <Grid size={{ xs: 12 }}>
              <TextField
                label="Cidade" size="small" fullWidth required={!travado} disabled={travado} value={f.cidade}
                onChange={(ev) => setF({ ...f, cidade: ev.target.value })} slotProps={{ htmlInput: { maxLength: 50 } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 4 }}>
              <Lookup<string> tipo="estado" label="UF" required={!travado} disabled={travado} value={f.uf} onChange={(uf) => void trocarUf(uf)} />
            </Grid>
            <Grid size={{ xs: 12, sm: 8 }}>
              <Lookup tipo="pais" label="País" required={!travado} disabled={travado} value={f.idPais} onChange={(id) => void trocarPais(id)} />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label="CEP" size="small" fullWidth disabled={travado} value={f.cep} onChange={(ev) => setF({ ...f, cep: ev.target.value })}
                slotProps={{ input: { inputComponent: CEPMask as any } }}
              />
            </Grid>
            <Grid size={{ xs: 12, sm: 6 }}>
              <TextField
                label="Cód. IBGE" size="small" fullWidth disabled={travado} value={f.codigoIBGE}
                onChange={(ev) => setF({ ...f, codigoIBGE: ev.target.value })} slotProps={{ htmlInput: { maxLength: 7 } }}
              />
            </Grid>
            <Grid size={{ xs: 12 }}>
              <TextField
                label="Bairro" size="small" fullWidth required value={f.bairro} onChange={(ev) => setF({ ...f, bairro: ev.target.value })}
                slotProps={{ htmlInput: { maxLength: 100 } }}
              />
            </Grid>
          </Grid>
          {info && <Alert severity="info" sx={{ mt: 2 }}>{info}</Alert>}
          {erros.length > 0 && <Alert severity="error" sx={{ mt: 2, whiteSpace: 'pre-line' }}>{erros.join('\n')}</Alert>}
        </Box>
      </DialogContent>
      <DialogActions>
        <Button onClick={onCancelar}>Sair</Button>
        <Button variant="contained" onClick={() => void confirmar()} disabled={gravando}>Confirmar</Button>
      </DialogActions>
    </DialogoResponsivo>
  );
};
