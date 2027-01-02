import React from 'react';
import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { TipoComissaoCadastroConfig } from './TipoComissaoCadastroConfig';
import { TipoComissaoForm } from './TipoComissaoForm';
import type { ITipoComissaoForm } from './types';

// Tela Tipo comissão — docs/spec_ftipocomissao.md v1.0 (TC-D1). Rotina 97 (GLOROTINA, módulo Acesso Global) →
// '/acesso-global/tipocomissao' (MenuService.FormatRota).

const config = new TipoComissaoCadastroConfig();

export const FTipoComissao: React.FC = () => (
  <CadastroBasePage<ITipoComissaoForm>
    config={config}
    renderForm={(modo, registro, onSave) => <TipoComissaoForm mode={modo} record={registro} onSave={onSave} />}
  />
);

export default FTipoComissao;
