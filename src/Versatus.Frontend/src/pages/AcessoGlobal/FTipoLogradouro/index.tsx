import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_TIPO_LOGRADOURO } from './descricao';

export const FTipoLogradouro: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_TIPO_LOGRADOURO} />;

export default FTipoLogradouro;
