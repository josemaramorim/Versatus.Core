import React from 'react';
import { CadastroDinamicoPage } from '../../../components/crud/CadastroDinamico';
import { DESCRICAO_CLIENTE_CONCEITO } from './descricao';

export const FClienteConceito: React.FC = () => <CadastroDinamicoPage descricao={DESCRICAO_CLIENTE_CONCEITO} />;

export default FClienteConceito;
