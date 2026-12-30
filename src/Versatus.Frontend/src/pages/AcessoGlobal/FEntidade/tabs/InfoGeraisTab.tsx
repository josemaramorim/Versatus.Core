import React from 'react';
import { Box, Tabs, Tab } from '@mui/material';
import type { IInfoGeraisTabProps } from '../types';
import { Alert } from '@mui/material';
import { useFormContext } from 'react-hook-form';
import { EnderecosGrade } from './EnderecosGrade';
import { TelefonesGrade } from './TelefonesGrade';
import { ContatosGrade } from './ContatosGrade';
import { CnaesGrade } from './CnaesGrade';
import { EmpresasGrade } from './EmpresasGrade';

export const InfoGeraisTab: React.FC<IInfoGeraisTabProps> = ({
  isBrowse,
  activeInfoTab,
  setActiveInfoTab
}) => {
  const { watch } = useFormContext();
  const juridica = watch('tipoPessoa') === 3;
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

      {/* CNAEs e empresas vinculadas (spec_entidade_cnaes_empresas). CNAE só da jurídica (ED-D5, RV-54). */}
      {activeInfoTab === 3 && (juridica
        ? <CnaesGrade isBrowse={isBrowse} />
        : <Alert severity="info">O CNAE é informado só para pessoa jurídica.</Alert>)}
      {activeInfoTab === 4 && <EmpresasGrade isBrowse={isBrowse} />}
    </Box>
  );
};

