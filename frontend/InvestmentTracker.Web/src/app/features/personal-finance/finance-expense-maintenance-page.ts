import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { forkJoin, Subscription } from 'rxjs';
import { formatBrazilianNumber } from '../../core/brazilian-number';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { EditPanel } from '../../shared/edit-panel';
import { UnsavedForm } from '../../shared/unsaved-changes';
import { financeAmount, financeDate, financeMoney } from './finance-format';

const endpoint = '/api/personal-finance/expenses/maintenance';
interface CatalogEntry { id: number; name: string; archived: boolean }
interface Catalog { accounts: CatalogEntry[]; cards: CatalogEntry[]; categories: CatalogEntry[] }
interface Recurrence {
  id: string; name: string; currency: string; accountId: number | null; cardId: number | null; credit: boolean;
  firstCompetence: string; suggestedFrom: string; intervalMonths: number; categoryId: number; amount: string;
  status: 'Active' | 'Paused' | 'Ended';
}
interface Draft {
  position: number; competence: string; due: string; intervalMonths: number; endCompetence: string | null;
  categoryId: number; amount: string; estimated: boolean;
  preserved: { position: number; competence: string; fields: string }[];
}

@Component({
  selector: 'app-finance-expense-maintenance-page',
  imports: [RouterLink, MatButtonModule, ReactiveFormsModule, EditPanel, UnsavedForm],
  templateUrl: './finance-expense-maintenance-page.html',
  styleUrls: ['./finance-cash-page.css', './finance-expense-maintenance-page.css'],
})
export class FinanceExpenseMaintenancePage {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);
  private draftRequest?: Subscription;
  readonly privacy = inject(ValuePrivacy);
  readonly statusLabels = { Active: 'Ativa', Paused: 'Pausada', Ended: 'Encerrada' };
  readonly date = financeDate;
  readonly rows = signal<Recurrence[]>([]);
  readonly catalog = signal<Catalog>({ accounts: [], cards: [], categories: [] });
  readonly search = signal('');
  readonly status = signal('all');
  readonly listed = computed(() => {
    const term = this.normalize(this.search());
    return this.rows().filter(row => (this.status() === 'all' || row.status === this.status())
      && this.normalize(row.name).includes(term));
  });
  readonly categories = computed(() => this.catalog().categories.filter(row => !row.archived));
  readonly loading = signal(false);
  readonly pageError = signal('');
  readonly notice = signal('');
  readonly selected = signal<Recurrence | null>(null);
  readonly from = signal('');
  readonly loadedFrom = signal('');
  readonly draft = signal<Draft | null>(null);
  readonly previewing = signal(false);
  readonly busy = signal(false);
  readonly editorError = signal('');
  readonly form = this.fb.group({
    competence: '', due: '', intervalMonths: 1, endCompetence: '', categoryId: 0, amount: '', estimated: false,
  });

  constructor() { this.load(); }

  load() {
    this.loading.set(true);
    this.pageError.set('');
    forkJoin({
      list: this.http.get<{ items: Recurrence[] }>(endpoint, { timeout: 10_000 }),
      catalog: this.http.get<Catalog>('/api/personal-finance/catalogs', { timeout: 10_000 }),
    }).pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: ({ list, catalog }) => { this.rows.set(list.items); this.catalog.set(catalog); this.loading.set(false); },
      error: error => { this.pageError.set(apiError(error)); this.loading.set(false); },
    });
  }

  edit(row: Recurrence) {
    this.selected.set(row);
    this.from.set(row.suggestedFrom);
    this.loadedFrom.set('');
    this.draft.set(null);
    this.form.reset();
    this.notice.set('');
    this.preview();
  }

  preview(from = this.from()) {
    const row = this.selected();
    if (!row || !from || this.busy()) return;
    if (this.form.dirty && !window.confirm('Descartar as alterações e carregar a regra para a data escolhida?')) return;
    this.draftRequest?.unsubscribe();
    this.from.set(from);
    this.previewing.set(true);
    this.editorError.set('');
    this.draftRequest = this.http.get<Draft>(endpoint + '/' + row.id, { params: { from }, timeout: 10_000 })
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: draft => {
          this.form.reset({ competence: draft.competence, due: draft.due, intervalMonths: draft.intervalMonths,
            endCompetence: draft.endCompetence ?? '', categoryId: draft.categoryId,
            amount: formatBrazilianNumber(draft.amount), estimated: draft.estimated });
          this.draft.set(draft);
          this.loadedFrom.set(from);
          this.previewing.set(false);
        },
        error: error => { this.editorError.set(apiError(error)); this.previewing.set(false); },
      });
  }

  close() {
    this.draftRequest?.unsubscribe();
    this.previewing.set(false);
    this.selected.set(null);
  }

  save(element: HTMLFormElement) {
    const row = this.selected();
    const draft = this.draft();
    if (!row || !draft || this.previewing() || this.busy() || this.from() !== this.loadedFrom() || !element.reportValidity()) return;
    const form = this.form.getRawValue();
    let amount: string;
    try {
      if (!this.categories().some(category => category.id === form.categoryId)) throw new Error('Selecione uma categoria ativa.');
      amount = financeAmount(form.amount, 'Valor');
    } catch (error) {
      this.editorError.set(error instanceof Error ? error.message : 'Revise os dados informados.');
      return;
    }
    this.busy.set(true);
    this.editorError.set('');
    const payload = { ...form, amount, endCompetence: form.endCompetence || null, expectedCompetence: draft.competence };
    this.http.put(endpoint + '/' + row.id + '/' + draft.position, payload, { timeout: 15_000 })
      .pipe(takeUntilDestroyed(this.destroy)).subscribe({
        next: () => {
          this.busy.set(false);
          this.form.markAsPristine();
          this.close();
          this.notice.set('Regra da recorrência atualizada.');
          this.load();
        },
        error: error => { this.editorError.set(apiError(error)); this.busy.set(false); },
      });
  }

  frequency(months: number) {
    return months === 1 ? 'Mensal' : months === 12 ? 'Anual' : 'A cada ' + months + ' meses';
  }
  amount(row: Recurrence) { return financeMoney(row.amount, row.currency, this.privacy.hidden()); }
  category(row: Recurrence) { return this.catalog().categories.find(item => item.id === row.categoryId)?.name; }
  origin(row: Recurrence) {
    return (row.cardId === null ? this.catalog().accounts.find(item => item.id === row.accountId)
      : this.catalog().cards.find(item => item.id === row.cardId))?.name ?? 'Origem a definir';
  }
  private normalize(value: string) { return value.trim().normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('pt-BR'); }
}
