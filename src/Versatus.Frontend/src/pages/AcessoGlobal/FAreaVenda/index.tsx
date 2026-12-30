import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_AREA_VENDA } from './descricao';

export const FAreaVenda: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_AREA_VENDA} />;

export default FAreaVenda;
