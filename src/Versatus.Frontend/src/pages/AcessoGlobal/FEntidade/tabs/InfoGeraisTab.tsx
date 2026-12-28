import React from 'react';
import { 
  Box, 
  Tabs, 
  Tab, 
  FormControl, 
  Select, 
  MenuItem, 
  TextField,
  Alert
} from '@mui/material';
import { useFormContext, Controller } from 'react-hook-form';
import type { IEntidadeForm, IInfoGeraisTabProps } from '../types';
import { CEPMask } from '../../../../components/common/TextMasks';
import { GradeEdicao } from '../../../../components/common/GradeEdicao';
import { PapelEmMigracao } from './PapelEmMigracao';
import { TIPOS_ENDERECO } from '../enderecoTipo';

// isBrowse não é usado: endereços só para consulta até o RV-38.
export const InfoGeraisTab: React.FC<IInfoGeraisTabProps> = ({
  activeInfoTab,
  setActiveInfoTab
}) => {
  const { register, control, formState: { errors } } = useFormContext<IEntidadeForm>();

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

      {/* Info Geral Subtab 1: Endereços */}
      {activeInfoTab === 0 && (
        <>
        <Alert severity="info" sx={{ mb: 2 }}>
          Endereços ainda em migração — exibidos só para consulta, não são gravados por esta tela.
        </Alert>
        <GradeEdicao
          titulo="Lista de Endereços"
          name="enderecos"
          isBrowse={true}
          botaoAdicionarRotulo="Adicionar Endereço"
          defaultRow={{ tipo: 10, logradouro: '', numero: '', bairro: '', cidade: '', uf: 'SP', cep: '' }}
          colunas={[
            {
              header: 'Tipo',
              width: 150,
              renderCell: (idx) => (
                <Controller
                  name={`enderecos.${idx}.tipo`}
                  control={control}
                  render={({ field }) => (
                    <FormControl size="small" fullWidth disabled>
                      <Select {...field}>
                        {TIPOS_ENDERECO.map((t) => (
                          <MenuItem key={t.codigo} value={t.codigo}>{t.descricao}</MenuItem>
                        ))}
                      </Select>
                    </FormControl>
                  )}
                />
              )
            },
            {
              header: 'Logradouro',
              renderCell: (idx) => (
                <TextField 
                  {...register(`enderecos.${idx}.logradouro`)}
                  size="small" 
                  fullWidth 
                  disabled 
                  error={!!errors.enderecos?.[idx]?.logradouro}
                />
              )
            },
            {
              header: 'Nº',
              width: 90,
              renderCell: (idx) => (
                <TextField 
                  {...register(`enderecos.${idx}.numero`)}
                  size="small" 
                  disabled 
                  error={!!errors.enderecos?.[idx]?.numero}
                />
              )
            },
            {
              header: 'Bairro',
              renderCell: (idx) => (
                <TextField 
                  {...register(`enderecos.${idx}.bairro`)}
                  size="small" 
                  fullWidth 
                  disabled 
                  error={!!errors.enderecos?.[idx]?.bairro}
                />
              )
            },
            {
              header: 'Cidade',
              renderCell: (idx) => (
                <TextField 
                  {...register(`enderecos.${idx}.cidade`)}
                  size="small" 
                  fullWidth 
                  disabled 
                  error={!!errors.enderecos?.[idx]?.cidade}
                />
              )
            },
            {
              header: 'UF',
              width: 70,
              renderCell: (idx) => (
                <TextField 
                  {...register(`enderecos.${idx}.uf`)}
                  size="small" 
                  disabled 
                  error={!!errors.enderecos?.[idx]?.uf}
                  slotProps={{ htmlInput: { maxLength: 2 } }}
                  onChange={(e) => {
                    e.target.value = e.target.value.toUpperCase();
                  }}
                />
              )
            },
            {
              header: 'CEP',
              width: 120,
              renderCell: (idx) => (
                <TextField 
                  {...register(`enderecos.${idx}.cep`)}
                  size="small" 
                  disabled 
                  error={!!errors.enderecos?.[idx]?.cep}
                  slotProps={{
                    input: {
                      inputComponent: CEPMask as any
                    }
                  }}
                />
              )
            }
          ]}
        />
        </>
      )}

      {/* Telefones, contatos, CNAE e empresas: ainda em migração (RV-38/RV-39) */}
      {activeInfoTab === 1 && <PapelEmMigracao papel="telefones" />}
      {activeInfoTab === 2 && <PapelEmMigracao papel="contatos" />}
      {activeInfoTab === 3 && <PapelEmMigracao papel="CNAE" />}
      {activeInfoTab === 4 && <PapelEmMigracao papel="empresas vinculadas" />}
    </Box>
  );
};

