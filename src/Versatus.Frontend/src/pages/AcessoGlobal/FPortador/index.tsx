import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_PORTADOR } from './descricao';

export const FPortador: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_PORTADOR} />;

export default FPortador;
