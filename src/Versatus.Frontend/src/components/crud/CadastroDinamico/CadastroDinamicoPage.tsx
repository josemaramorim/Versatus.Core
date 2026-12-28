import React, { useMemo } from 'react';
import { CadastroBasePage } from '../CadastroBasePage';
import { CadastroDinamicoConfig } from './CadastroDinamicoConfig';
import { CadastroDinamicoForm } from './CadastroDinamicoForm';
import type { IDescricaoCadastroDinamico, RegistroDinamico } from './tipos';

// Tela do cadastro em grade: o CadastroBasePage de sempre, com a configuração e o formulário da descrição.

export const CadastroDinamicoPage: React.FC<{ descricao: IDescricaoCadastroDinamico }> = ({ descricao }) => {
  const config = useMemo(() => new CadastroDinamicoConfig(descricao), [descricao]);
  return (
    <CadastroBasePage<RegistroDinamico>
      config={config}
      renderForm={(modo, registro, onSave) => <CadastroDinamicoForm descricao={descricao} mode={modo} record={registro} onSave={onSave} />}
    />
  );
};
