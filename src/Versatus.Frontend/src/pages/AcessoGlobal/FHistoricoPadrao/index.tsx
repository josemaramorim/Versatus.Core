import React from 'react';
import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { HistoricoPadraoCadastroConfig } from './HistoricoPadraoCadastroConfig';
import { HistoricoPadraoForm } from './HistoricoPadraoForm';
import type { IHistoricoPadraoForm } from './types';

// Tela Histórico padrão — docs/spec_fhistoricopadrao.md v1.0 (E5-T09b0a). Rotina 27 (GLOROTINA, RotaWeb NULL, módulo
// Acesso Global) → '/acesso-global/historicopadrao' (MenuService.FormatRota).

const config = new HistoricoPadraoCadastroConfig();

export const FHistoricoPadrao: React.FC = () => (
  <CadastroBasePage<IHistoricoPadraoForm>
    config={config}
    renderForm={(modo, registro, onSave) => <HistoricoPadraoForm mode={modo} record={registro} onSave={onSave} />}
  />
);

export default FHistoricoPadrao;
