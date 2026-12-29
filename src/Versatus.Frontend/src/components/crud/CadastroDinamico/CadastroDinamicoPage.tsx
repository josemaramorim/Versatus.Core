import React, { useEffect, useMemo, useState } from 'react';
import { Alert } from '@mui/material';
import { CadastroBasePage } from '../CadastroBasePage';
import { CadastroDinamicoConfig } from './CadastroDinamicoConfig';
import { CadastroDinamicoForm } from './CadastroDinamicoForm';
import { descricaoComListas } from './opcoesDoBanco';
import type { IDescricaoCadastroDinamico, RegistroDinamico } from './tipos';

// Tela do cadastro em grade: o CadastroBasePage de sempre, com a configuração e o formulário da descrição.

export const CadastroDinamicoPage: React.FC<{ descricao: IDescricaoCadastroDinamico }> = ({ descricao: original }) => {
  // E7: com listas do banco, a tela espera carregá-las antes de abrir.
  const [descricao, setDescricao] = useState<IDescricaoCadastroDinamico | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  useEffect(() => {
    let ativo = true;
    descricaoComListas(original)
      .then((d) => ativo && setDescricao(d))
      .catch((e) => ativo && setErro(e instanceof Error ? e.message : String(e)));
    return () => {
      ativo = false;
    };
  }, [original]);
  const config = useMemo(() => (descricao ? new CadastroDinamicoConfig(descricao) : null), [descricao]);
  if (erro) return <Alert severity="error">{erro}</Alert>;
  if (!descricao || !config) return null;
  return (
    <CadastroBasePage<RegistroDinamico>
      config={config}
      renderForm={(modo, registro, onSave) => <CadastroDinamicoForm descricao={descricao} mode={modo} record={registro} onSave={onSave} />}
    />
  );
};
