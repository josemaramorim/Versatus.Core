import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_CNAE } from './descricao';

export const FCnae: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_CNAE} />;

export default FCnae;
