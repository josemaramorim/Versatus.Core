import React from 'react';
import { CadastroBasePage } from '../../../components/crud/CadastroBasePage';
import { MovimentoCadastroConfig } from './MovimentoCadastroConfig';
import { MovimentoEdicaoForm } from './MovimentoEdicaoForm';
import type { IMovimentoForm } from './types';

// Tela Movimento de caixa/conta (lançamento manual) — docs/spec_fmovimentocaixabanco.md v1.0 (E5-T09a).
// IDs UI-Mxx / VAL-E5-xx: spec §5/§6. Rotina 30 (GLOROTINA, RotaWeb NULL) → '/financeiro/movimentocaixabanco'.

const config = new MovimentoCadastroConfig();

export const FMovimentoCaixaBanco: React.FC = () => (
  <CadastroBasePage<IMovimentoForm>
    config={config}
    renderForm={(modo, registro, onSave) => <MovimentoEdicaoForm mode={modo} record={registro} onSave={onSave} />}
  />
);

export default FMovimentoCaixaBanco;
