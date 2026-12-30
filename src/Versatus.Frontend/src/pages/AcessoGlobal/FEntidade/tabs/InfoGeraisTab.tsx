import React from 'react';
import { Box, Tabs, Tab } from '@mui/material';
import type { IInfoGeraisTabProps } from '../types';
import { PapelEmMigracao } from './PapelEmMigracao';
import { EnderecosGrade } from './EnderecosGrade';
import { TelefonesGrade } from './TelefonesGrade';
import { ContatosGrade } from './ContatosGrade';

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
          variant="scrollable"
          scrollButtons="auto"
          allowScrollButtonsMobile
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

      {/* Telefones e contatos (spec_entidade_telefones_contatos) */}
      {activeInfoTab === 1 && <TelefonesGrade isBrowse={isBrowse} />}
      {activeInfoTab === 2 && <ContatosGrade isBrowse={isBrowse} />}

      {/* CNAE e empresas: ainda em migração (RV-38c) */}
      {activeInfoTab === 3 && <PapelEmMigracao papel="CNAE" />}
      {activeInfoTab === 4 && <PapelEmMigracao papel="empresas vinculadas" />}
    </Box>
  );
};

