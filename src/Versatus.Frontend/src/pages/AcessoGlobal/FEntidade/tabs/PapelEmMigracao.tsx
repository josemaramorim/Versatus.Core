import { Alert, Box } from '@mui/material';

/**
 * Aba de papel da entidade cujo backend ainda não foi migrado (spec_fentidade_lookup EL-02).
 * Os campos do papel não são gravados pelo servidor, e as opções de FK eram fixas no código
 * (RV-29); por isso a aba mostra só o aviso. O papel em si continua sendo marcado e
 * desmarcado nos Papéis corporativos. Cada aba volta com a tarefa da sua lista RV-31..RV-37.
 */
export function PapelEmMigracao({ papel }: { papel: string }) {
  return (
    <Box sx={{ p: 2 }}>
      <Alert severity="info">
        Dados de {papel} ainda em migração — não são gravados por esta tela.
      </Alert>
    </Box>
  );
}
