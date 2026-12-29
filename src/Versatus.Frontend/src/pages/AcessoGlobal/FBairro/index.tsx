import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_BAIRRO } from './descricao';

export const FBairro: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_BAIRRO} />;

export default FBairro;
