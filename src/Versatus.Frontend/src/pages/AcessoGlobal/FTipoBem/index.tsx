import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_TIPO_BEM } from './descricao';

export const FTipoBem: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_TIPO_BEM} />;

export default FTipoBem;
