import React, { useEffect, useRef, useState } from 'react';
import { Alert, Box, Button, CircularProgress, DialogActions, DialogContent, DialogTitle } from '@mui/material';
import { DialogoResponsivo } from '../DialogoResponsivo';
import { TabScopeContext } from '../../../context/TabsContext';
import { carregarCadastro, persistirCadastro } from '../../crud/persistirCadastro';
import type { BaseCadastroConfig, CadastroModalMode } from '../../../types/cadastro';
import { normalizarChave } from './logica';
import type { ChaveLookup, FormCadastro, ICadastroLookup } from './tipos';

// Botão Info do Lookup: o cadastro da FK por cima da tela atual — docs/spec_componente_lookup.md §2
// (LookupHelper.ExecutarRotina: com valor → LoadObject; sem valor → JustLoadForm; OK → o id volta ao campo).

export interface ICadastroDialogoProps {
  aberto: boolean;
  cadastro: ICadastroLookup;
  modo: CadastroModalMode;
  id: ChaveLookup | null;
  onFechar: () => void;
  /** Gravou: o id gravado volta ao campo. */
  onGravado: (id: ChaveLookup) => void;
}

/** Id de escopo que não é de nenhuma aba (o `null` cairia na aba ativa). */
export const ESCOPO_DIALOGO = 'lookup-cadastro-dialogo';

const TITULO_MODO: Partial<Record<CadastroModalMode, string>> = { insert: 'Novo', edit: 'Alterar', view: 'Visualizar' };

export const CadastroDialogo: React.FC<ICadastroDialogoProps> = ({ aberto, cadastro, modo, id, onFechar, onGravado }) => {
  const [carregado, setCarregado] = useState<{ config: BaseCadastroConfig<any>; Form: FormCadastro } | null>(null);
  const [registro, setRegistro] = useState<any>(null);
  const [erro, setErro] = useState('');
  const [gravando, setGravando] = useState(false);
  const corpo = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!aberto) return;
    let ativo = true;
    setErro('');
    setRegistro(null);
    void (async () => {
      const c = await cadastro.carregar();
      if (!ativo) return;
      setCarregado(c);
      const r = id && modo !== 'insert' ? await carregarCadastro(c.config, id) : c.config.getDefaultValues();
      if (!ativo) return;
      if (r == null) setErro(`Registro ${id} não encontrado.`);
      setRegistro(r ?? c.config.getDefaultValues());
    })();
    return () => {
      ativo = false;
    };
  }, [aberto, cadastro, modo, id]);

  const gravar = async (dados: any) => {
    if (!carregado || modo === 'view') return;
    setGravando(true);
    setErro('');
    try {
      const mesclado = modo === 'edit' ? { ...registro, ...dados } : dados;
      const r = await persistirCadastro(carregado.config, modo === 'edit' ? 'edit' : 'insert', mesclado);
      if (!r.ok) {
        if (!r.cancelado) setErro(r.mensagem);
        return;
      }
      onGravado(normalizarChave(r.id));
    } finally {
      setGravando(false);
    }
  };

  // O formulário tem o botão escondido `crud-submit-btn`; procura o deste diálogo, não o da tela de baixo.
  const enviar = () => corpo.current?.querySelector<HTMLButtonElement>('#crud-submit-btn')?.click();

  const Form = carregado?.Form;
  return (
    <DialogoResponsivo open={aberto} onClose={onFechar} maxWidth="lg" fullWidth>
      <DialogTitle>
        {carregado ? `${carregado.config.getTitulo()} — ${TITULO_MODO[modo] ?? ''}` : 'Carregando...'}
      </DialogTitle>
      {/* O diálogo é um portal: eventos de submit/teclado não devem chegar ao formulário da tela de baixo. */}
      <DialogContent dividers ref={corpo} onSubmit={(e) => e.stopPropagation()} onKeyDown={(e) => e.stopPropagation()}>
        {erro && (
          <Alert severity="error" sx={{ mb: 2, whiteSpace: 'pre-line' }}>
            {erro}
          </Alert>
        )}
        {Form && registro ? (
          // Escopo próprio (nenhuma aba tem este id): o formulário não marca a tela de baixo como alterada.
          <TabScopeContext.Provider value={ESCOPO_DIALOGO}>
            <Form mode={modo} record={registro} onSave={gravar} />
          </TabScopeContext.Provider>
        ) : (
          <Box sx={{ display: 'flex', justifyContent: 'center', p: 4 }}>
            <CircularProgress size={28} />
          </Box>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onFechar}>{modo === 'view' ? 'Fechar' : 'Cancelar'}</Button>
        {modo !== 'view' && (
          <Button variant="contained" onClick={enviar} disabled={!Form || !registro || gravando}>
            {gravando ? 'Gravando...' : 'Gravar'}
          </Button>
        )}
      </DialogActions>
    </DialogoResponsivo>
  );
};
