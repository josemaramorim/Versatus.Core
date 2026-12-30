import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_CATEGORIA } from './descricao';

export const FCategoria: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_CATEGORIA} />;

export default FCategoria;
