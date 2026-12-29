import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_PAIS } from './descricao';

export const FPais: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_PAIS} />;

export default FPais;
