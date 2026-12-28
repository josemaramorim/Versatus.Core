import React from 'react';
import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { IndiceEconomicoCadastroConfig } from './IndiceEconomicoCadastroConfig';
import { IndiceEconomicoForm } from './IndiceEconomicoForm';
import type { IIndiceEconomicoForm } from './types';

// Tela Índice econômico — docs/spec_findiceeconomico.md v1.0 (E5-T09b0c0). Rotina 36 (GLOROTINA, módulo Acesso
// Global) → '/acesso-global/indiceeconomico' (MenuService.FormatRota).

const config = new IndiceEconomicoCadastroConfig();

export const FIndiceEconomico: React.FC = () => (
  <CadastroBasePage<IIndiceEconomicoForm>
    config={config}
    renderForm={(modo, registro, onSave) => <IndiceEconomicoForm mode={modo} record={registro} onSave={onSave} />}
  />
);

export default FIndiceEconomico;
