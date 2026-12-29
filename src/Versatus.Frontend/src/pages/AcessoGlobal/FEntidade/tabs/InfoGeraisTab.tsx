import React from 'react';
import { Box, Tabs, Tab } from '@mui/material';
import type { IInfoGeraisTabProps } from '../types';
import { PapelEmMigracao } from './PapelEmMigracao';
import { EnderecosGrade } from './EnderecosGrade';

export const InfoGeraisTab: React.FC<IInfoGeraisTabProps> = ({
  isBrowse,
  activeInfoTab,
  setActiveInfoTab
}) => {
  return (
    <Box>
      <Box sx={{ borderBottom: 1, borderColor: 'divider', mb: 2 }}>
        <Tabs 
          value={activeInfoTab} 
          onChange={(_, val) => setActiveInfoTab(val)} 
        >
          <Tab label="1. Endereços" />
          <Tab label="2. Telefones" />
          <Tab label="3. Contatos" />
          <Tab label="4. CNAE" />
          <Tab label="5. Empresas Vinculadas" />
        </Tabs>
      </Box>

      {/* Info Geral Subtab 1: Endereços (spec_entidade_enderecos) */}
      {activeInfoTab === 0 && <EnderecosGrade isBrowse={isBrowse} />}

      {/* Telefones, contatos, CNAE e empresas: ainda em migração (RV-38/RV-39) */}
      {activeInfoTab === 1 && <PapelEmMigracao papel="telefones" />}
      {activeInfoTab === 2 && <PapelEmMigracao papel="contatos" />}
      {activeInfoTab === 3 && <PapelEmMigracao papel="CNAE" />}
      {activeInfoTab === 4 && <PapelEmMigracao papel="empresas vinculadas" />}
    </Box>
  );
};

