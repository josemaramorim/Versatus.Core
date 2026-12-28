import React from 'react';
import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { TipoDocumentoCadastroConfig } from './TipoDocumentoCadastroConfig';
import { TipoDocumentoForm } from './TipoDocumentoForm';
import type { ITipoDocumentoForm } from './types';

// Tela Tipo de documento — docs/spec_ftipodocumento.md v1.0 (E5-T09b0b). Rotina 5 (GLOROTINA, RotaWeb NULL, módulo
// Acesso Global) → '/acesso-global/tipodocumento' (MenuService.FormatRota).

const config = new TipoDocumentoCadastroConfig();

export const FTipoDocumento: React.FC = () => (
  <CadastroBasePage<ITipoDocumentoForm>
    config={config}
    renderForm={(modo, registro, onSave) => <TipoDocumentoForm mode={modo} record={registro} onSave={onSave} />}
  />
);

export default FTipoDocumento;
