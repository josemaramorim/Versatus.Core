import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_NATUREZA_JURIDICA } from './descricao';

export const FNaturezaJuridica: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_NATUREZA_JURIDICA} />;

export default FNaturezaJuridica;
