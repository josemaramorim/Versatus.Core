import React from 'react';
import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { DocumentoCadastroConfig } from './DocumentoCadastroConfig';
import { DocumentoEdicaoForm } from './DocumentoEdicaoForm';
import type { IDocumentoForm } from './types';

// Tela Documento financeiro — docs/spec_fdocumento.md. IDs UI-Dxx: spec §5.
// E4-T09a1: lista e consulta (DocumentoConsulta). E4-T09a2: Novo/Alterar/Excluir com os valores padrão (edicao/*).
// Cancelar e Manutenção: E4-T09a3.

const config = new DocumentoCadastroConfig();

export { DocumentoConsulta } from './DocumentoConsulta';

export const FDocumento: React.FC = () => (
  <CadastroBasePage<IDocumentoForm>
    config={config}
    renderForm={(modo, registro, onSave) => <DocumentoEdicaoForm mode={modo} record={registro} onSave={onSave} />}
  />
);

export default FDocumento;
