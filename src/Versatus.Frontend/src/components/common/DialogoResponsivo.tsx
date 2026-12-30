import React from 'react';
import { Dialog, useMediaQuery, useTheme } from '@mui/material';
import type { DialogProps } from '@mui/material';

/**
 * Dialog do MUI que ocupa a tela inteira abaixo de `sm` (600px) — spec_front_responsivo, Fase 2.
 * Toda janela de diálogo do sistema usa este componente (a trava em responsivoComponentes.test.ts reprova
 * `<Dialog` solto). Quem passar `fullScreen` explícito prevalece.
 */
export const DialogoResponsivo: React.FC<DialogProps> = (props) => {
  const theme = useTheme();
  const telaCheia = useMediaQuery(theme.breakpoints.down('sm'), { noSsr: true });
  return <Dialog fullScreen={telaCheia} {...props} />;
};
