import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_CIDADE } from './descricao';

export const FCidade: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_CIDADE} />;

export default FCidade;
