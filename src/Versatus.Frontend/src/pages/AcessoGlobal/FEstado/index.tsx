import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_ESTADO } from './descricao';

export const FEstado: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_ESTADO} />;

export default FEstado;
