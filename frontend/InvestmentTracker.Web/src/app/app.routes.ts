import { inject } from '@angular/core';
import { UnsavedChanges } from './shared/unsaved-registry';
import { PageContexts } from './shared/page-context';
import { Routes } from '@angular/router';
import { catalogs } from './features/catalogs/catalog.models';
import { financeCatalogOptions } from './features/personal-finance/finance-catalog-options';
const pageRoutes: Routes = [
  {
    path: 'personal-finance/expense-maintenance',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-expense-maintenance-page').then(m => m.FinanceExpenseMaintenancePage),
  },
  {
    path: 'personal-finance/planning',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-planning-page').then(m => m.FinancePlanningPage),
  },
  {
    path: 'personal-finance/projection',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-projection-page').then(m => m.FinanceProjectionPage),
  },
  {
    path: 'personal-finance/calendar',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-calendar-page').then(m => m.FinanceCalendarPage),
  },
  {
    path: 'personal-finance/statements',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-statements-page').then(m => m.FinanceStatementsPage),
  },
  {
    path: 'personal-finance/expenses',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-expenses-page').then(m => m.FinanceExpensesPage),
  },
  {
    path: 'personal-finance/cash',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-cash-page').then(m => m.FinanceCashPage),
  },
  ...financeCatalogOptions.map(({ key }) => ({
    path: 'personal-finance/catalogs/' + key,
    data: { area: 'personal-finance', financeCatalog: key },
    loadComponent: () => import('./features/personal-finance/finance-catalogs-page').then(m => m.FinanceCatalogsPage),
  })),
  {
    path: 'personal-finance/catalogs',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/finance-catalog-hub').then(m => m.FinanceCatalogHub),
  },
  {
    path: 'personal-finance',
    data: { area: 'personal-finance' },
    loadComponent: () => import('./features/personal-finance/personal-finance-page').then(m => m.PersonalFinancePage),
  },
  { path: 'classifications', data: { catalogGroup: 'classifications' }, loadComponent: () => import('./features/catalogs/catalog-hub').then(m => m.CatalogHub) },
  { path: 'references', data: { catalogGroup: 'references' }, loadComponent: () => import('./features/catalogs/catalog-hub').then(m => m.CatalogHub) },
  { path: 'movements', loadComponent: () => import('./features/movements/movements-page').then(m => m.MovementsPage) },
  { path: 'income', loadComponent: () => import('./features/income/income-page').then(m => m.IncomePage) },
  { path: 'trades', loadComponent: () => import('./features/trades/trades-page').then(m => m.TradesPage) },
  {
    path: 'history',
    loadComponent: () => import('./features/history/history-page').then((m) => m.HistoryPage),
  },
  {
    path: 'external-assets',
    loadComponent: () =>
      import('./features/external-assets/external-assets-page').then((m) => m.ExternalAssetsPage),
  },
  {
    path: 'dashboard',
    loadComponent: () => import('./features/dashboard/dashboard-page').then((m) => m.DashboardPage),
  },
  {
    path: 'allocation',
    loadComponent: () => import('./features/allocation/targets-page').then((m) => m.TargetsPage),
  },
  {
    path: 'contributions',
    loadComponent: () =>
      import('./features/allocation/contributions-page').then((m) => m.ContributionsPage),
  },
  {
    path: 'portfolio',
    loadComponent: () => import('./features/portfolio/portfolio-page').then((m) => m.PortfolioPage),
  },
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'assets',
    loadComponent: () => import('./features/assets/assets-page').then((m) => m.AssetsPage),
  },
  ...catalogs.map((catalog) => ({
    path: catalog.key,
    data: { catalog: catalog.key },
    loadComponent: () => import('./features/catalogs/catalog-page').then((m) => m.CatalogPage),
  })),
  { path: '**', redirectTo: 'dashboard' },
];

export const routes: Routes = pageRoutes.map(route => ({ ...route, canDeactivate: [() => {
  const contexts = inject(PageContexts);
  if (!inject(UnsavedChanges).confirmWithin()) return false;
  contexts.capture();
  return true;
}] }));
