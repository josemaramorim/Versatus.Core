import type { SvgIconComponent } from '@mui/icons-material';
import AccountBalance from '@mui/icons-material/AccountBalance';
import AdminPanelSettings from '@mui/icons-material/AdminPanelSettings';
import Apartment from '@mui/icons-material/Apartment';
import Apps from '@mui/icons-material/Apps';
import Article from '@mui/icons-material/Article';
import BarChart from '@mui/icons-material/BarChart';
import Build from '@mui/icons-material/Build';
import Description from '@mui/icons-material/Description';
import DirectionsBus from '@mui/icons-material/DirectionsBus';
import DirectionsCar from '@mui/icons-material/DirectionsCar';
import Engineering from '@mui/icons-material/Engineering';
import Factory from '@mui/icons-material/Factory';
import Folder from '@mui/icons-material/Folder';
import Gavel from '@mui/icons-material/Gavel';
import Inventory2 from '@mui/icons-material/Inventory2';
import LocalShipping from '@mui/icons-material/LocalShipping';
import ManageAccounts from '@mui/icons-material/ManageAccounts';
import MeetingRoom from '@mui/icons-material/MeetingRoom';
import Payment from '@mui/icons-material/Payment';
import People from '@mui/icons-material/People';
import PointOfSale from '@mui/icons-material/PointOfSale';
import PrecisionManufacturing from '@mui/icons-material/PrecisionManufacturing';
import Receipt from '@mui/icons-material/Receipt';
import ReceiptLong from '@mui/icons-material/ReceiptLong';
import Scale from '@mui/icons-material/Scale';
import School from '@mui/icons-material/School';
import ShoppingBag from '@mui/icons-material/ShoppingBag';
import ShoppingCart from '@mui/icons-material/ShoppingCart';
import Storefront from '@mui/icons-material/Storefront';
import Warehouse from '@mui/icons-material/Warehouse';

/**
 * Ícones dos módulos (FR-06, spec_front_responsivo). São os nomes gravados em GLOMODULO.IconeMui no banco
 * (28 em 2026-12-29). Lista explícita em vez de `import * as MuiIcons`, que trazia os ~2.000 ícones da
 * biblioteca para o arquivo principal. Um módulo com ícone novo no banco precisa do nome acrescentado aqui;
 * até lá, usa o ícone padrão.
 */
export const ICONES_MODULO: Record<string, SvgIconComponent> = {
  AccountBalance,
  AdminPanelSettings,
  Apartment,
  Article,
  BarChart,
  Build,
  Description,
  DirectionsBus,
  DirectionsCar,
  Engineering,
  Factory,
  Gavel,
  Inventory2,
  LocalShipping,
  ManageAccounts,
  MeetingRoom,
  Payment,
  People,
  PointOfSale,
  PrecisionManufacturing,
  Receipt,
  ReceiptLong,
  Scale,
  School,
  ShoppingBag,
  ShoppingCart,
  Storefront,
  Warehouse,
};

export const IconeApps = Apps;
export const IconeFolder = Folder;

/** Ícone do módulo pelo nome do banco; sem nome ou nome fora da lista → `padrao`. */
export function iconeModulo(nome: string | null | undefined, padrao: SvgIconComponent = Folder): SvgIconComponent {
  if (!nome) return padrao;
  return ICONES_MODULO[nome] ?? padrao;
}
