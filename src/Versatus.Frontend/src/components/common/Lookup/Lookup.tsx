import React, { useEffect, useMemo, useRef, useState } from 'react';
import { Autocomplete, Box, CircularProgress, IconButton, InputAdornment, TextField, Tooltip } from '@mui/material';
import InfoOutlinedIcon from '@mui/icons-material/InfoOutlined';
import { buildApiEndpoint, getApiHeaders } from '../../../config/api';
import { useMenuOpcional } from '../../../context/MenuContext';
import type { CadastroModalMode } from '../../../types/cadastro';
import { CATALOGO_LOOKUP } from './catalogo';
import type { TipoLookup } from './catalogo';
import { CadastroDialogo } from './CadastroDialogo';
import { ehTeclaInfo, itensDaRota, modoDoCadastro, mostrarBotaoInfo, temValor } from './logica';
import type { BuscaLookup, ChaveLookup, IEntradaLookup, IItemLookup } from './tipos';

// Campo de FK (Regra 20) — substitui o LookupEdit do legado. docs/spec_componente_lookup.md v1.0 §2.

/** `K`: tipo da chave (número por padrão; texto para chaves como a UF — RV-49). */
export interface ILookupProps<K extends ChaveLookup = number> {
  /** Tipo de FK no catálogo (`catalogo.ts`): define a busca padrão e o cadastro do botão Info. */
  tipo: TipoLookup;
  label: string;
  value: K | null;
  onChange: (id: K | null, item: IItemLookup | null) => void;
  required?: boolean;
  disabled?: boolean;
  error?: boolean;
  helperText?: React.ReactNode;
  /** Troca a rota da busca (ex.: com filtros da tela): `{endpoint}?texto=`. */
  endpoint?: string;
  /** Troca a busca por uma função própria. */
  buscar?: BuscaLookup;
}

const buscarNaRota = async (rota: string, texto: string): Promise<IItemLookup[]> => {
  const separador = rota.includes('?') ? '&' : '?';
  const url = `${buildApiEndpoint(rota)}${separador}texto=${encodeURIComponent(texto)}`;
  const resposta = await fetch(url, { headers: getApiHeaders({ Accept: 'application/json' }) });
  return resposta.ok ? itensDaRota(await resposta.json()) : [];
};

export function Lookup<K extends ChaveLookup = number>({
  tipo,
  label,
  value,
  onChange,
  required,
  disabled,
  error,
  helperText,
  endpoint,
  buscar: buscarProprio,
}: ILookupProps<K>): React.ReactElement {
  const entrada: IEntradaLookup = CATALOGO_LOOKUP[tipo];
  const chaveBusca = `${tipo}|${endpoint ?? ''}`;

  // Ref: a busca própria costuma ser recriada a cada render; os efeitos abaixo não devem disparar por isso.
  const buscaPropria = useRef(buscarProprio);
  buscaPropria.current = buscarProprio;
  const buscar = (texto: string): Promise<IItemLookup[]> => {
    if (buscaPropria.current) return buscaPropria.current(texto);
    if (endpoint) return buscarNaRota(endpoint, texto);
    return typeof entrada.busca === 'string' ? buscarNaRota(entrada.busca, texto) : entrada.busca(texto);
  };

  const [opcoes, setOpcoes] = useState<IItemLookup[]>([]);
  const [selecionado, setSelecionado] = useState<IItemLookup | null>(null);
  const [texto, setTexto] = useState('');
  const [carregando, setCarregando] = useState(false);
  const [dialogo, setDialogo] = useState<CadastroModalMode>('none');
  const temporizador = useRef<ReturnType<typeof setTimeout> | null>(null);

  const menu = useMenuOpcional();
  const comInfo = mostrarBotaoInfo(entrada, menu?.modulos);

  // Resolve a descrição do valor carregado do registro.
  useEffect(() => {
    let ativo = true;
    if (!temValor(value)) {
      setSelecionado(null);
      return;
    }
    if (selecionado?.id === value) return;

    const v = value as K;
    buscar(String(v))
      .then((itens) => {
        if (ativo) setSelecionado(itens.find((i) => i.id === v) ?? { id: v, descricao: `#${v}` });
      })
      .catch(() => ativo && setSelecionado({ id: v, descricao: `#${v}` }));

    return () => {
      ativo = false;
    };
  }, [value, chaveBusca]); // eslint-disable-line react-hooks/exhaustive-deps

  // Busca com atraso enquanto o usuário digita.
  useEffect(() => {
    if (disabled) return;
    if (temporizador.current) clearTimeout(temporizador.current);
    temporizador.current = setTimeout(() => {
      setCarregando(true);
      buscar(texto)
        .then(setOpcoes)
        .catch(() => setOpcoes([]))
        .finally(() => setCarregando(false));
    }, 300);
    return () => {
      if (temporizador.current) clearTimeout(temporizador.current);
    };
  }, [texto, chaveBusca, disabled]); // eslint-disable-line react-hooks/exhaustive-deps

  const opcoesComSelecionado = useMemo(
    () => (selecionado && !opcoes.some((o) => o.id === selecionado.id) ? [selecionado, ...opcoes] : opcoes),
    [opcoes, selecionado],
  );

  const modoInfo = modoDoCadastro(value, Boolean(disabled));
  const abrirInfo = () => {
    if (comInfo && modoInfo !== 'none') setDialogo(modoInfo);
  };

  const aoGravar = (gravado: ChaveLookup) => {
    const id = gravado as K;
    setDialogo('none');
    // Força reler a descrição (o registro pode ter mudado no cadastro).
    setSelecionado(null);
    setOpcoes([]);
    onChange(id, null);
    void buscar(String(id)).then((itens) => {
      const item = itens.find((i) => i.id === id) ?? { id, descricao: `#${id}` };
      setSelecionado(item);
    });
  };

  const botaoInfo = comInfo ? (
    <Tooltip title="Informação (F5)">
      <span>
        <IconButton size="small" aria-label="Informação" onClick={abrirInfo} disabled={modoInfo === 'none'} edge="end">
          <InfoOutlinedIcon fontSize="small" />
        </IconButton>
      </span>
    </Tooltip>
  ) : null;

  return (
    <Box sx={{ display: 'flex', alignItems: 'flex-start', width: '100%' }}>
      <Autocomplete<IItemLookup>
        size="small"
        fullWidth
        disabled={disabled}
        options={opcoesComSelecionado}
        value={selecionado}
        filterOptions={(x) => x}
        getOptionLabel={(o) => o.descricao}
        isOptionEqualToValue={(a, b) => a.id === b.id}
        loading={carregando}
        noOptionsText="Nenhum registro encontrado"
        loadingText="Buscando..."
        onInputChange={(_, novoTexto, motivo) => {
          if (motivo === 'input') setTexto(novoTexto);
        }}
        onChange={(_, item) => {
          setSelecionado(item);
          onChange((item?.id ?? null) as K | null, item);
        }}
        onKeyDown={(e) => {
          if (ehTeclaInfo(e.key)) {
            e.preventDefault();
            abrirInfo();
          }
        }}
        renderInput={(params) => (
          <TextField
            {...params}
            variant="outlined"
            label={label}
            required={required}
            error={error}
            helperText={helperText}
            slotProps={{
              ...params.slotProps,
              input: {
                ...params.slotProps.input,
                endAdornment: (
                  <>
                    {carregando ? <CircularProgress color="inherit" size={16} /> : null}
                    {params.slotProps.input.endAdornment}
                    {botaoInfo && !disabled && <InputAdornment position="end">{botaoInfo}</InputAdornment>}
                  </>
                ),
              },
            }}
          />
        )}
      />
      {/* Campo desabilitado não recebe clique: no modo "só ver" o ícone fica ao lado do campo. */}
      {botaoInfo && disabled && <Box sx={{ pt: 0.5, pl: 0.5 }}>{botaoInfo}</Box>}
      {entrada.cadastro && dialogo !== 'none' && (
        <CadastroDialogo
          aberto
          cadastro={entrada.cadastro}
          modo={dialogo}
          id={value}
          onFechar={() => setDialogo('none')}
          onGravado={aoGravar}
        />
      )}
    </Box>
  );
}
