import { HttpClient } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { Observable, Subscription, finalize } from 'rxjs';
import { formatBrazilianNumber } from '../../core/brazilian-number';
import { createRequestId } from '../../core/request-id';
import { apiError } from '../../core/services/api-error';
import { ValuePrivacy } from '../../core/value-privacy';
import { EditPanel } from '../../shared/edit-panel';
import { UnsavedForm } from '../../shared/unsaved-changes';
import { financeAmount, financeDate, financeMoney, financeToday } from './finance-format';

const endpoint = '/api/personal-finance/planning';
interface Account { id: number; name: string; currency: string; archived: boolean }
interface Category { id: number; name: string; archived: boolean }
interface Budget { accountId: number; categoryId: number; limit: string; paid: string; committed: string; unallocated: string; excess: string }
interface Margin { accountId: number; amount: string }
interface Reserve {
  id: string; accountId: number; name: string; amount: string; held: string;
  expenseId: string | null; position: number | null; expenseName: string | null; competence: string | null;
}
interface Occurrence { expenseId: string; position: number; name: string; competence: string; due: string }
type OccurrenceChoice = Omit<Occurrence, 'due'>;
interface Plan { month: string; accounts: Account[]; categories: Category[]; budgets: Budget[]; margins: Margin[]; reserves: Reserve[] }
type Editor = { type: 'budget'; row?: Budget } | { type: 'margin' }
  | { type: 'reserve'; id: string; row?: Reserve } | { type: 'remove'; row: Reserve };

@Component({
  selector: 'app-finance-planning-page',
  imports: [RouterLink, MatButtonModule, ReactiveFormsModule, EditPanel, UnsavedForm],
  templateUrl: './finance-planning-page.html',
  styleUrls: ['./finance-cash-page.css', './finance-planning-page.css'],
})
export class FinancePlanningPage {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private readonly fb = inject(NonNullableFormBuilder);
  readonly privacy = inject(ValuePrivacy);
  private reportRequest?: Subscription;
  private occurrenceRequest?: Subscription;
  readonly month = signal(financeToday().slice(0, 7));
  readonly accountId = signal(0);
  readonly plan = signal<Plan | null>(null);
  readonly account = computed(() => this.plan()?.accounts.find(row => row.id === this.accountId()));
  readonly budgets = computed(() => this.plan()?.budgets.filter(row => row.accountId === this.accountId()) ?? []);
  readonly availableCategories = computed(() => this.plan()?.categories.filter(row => !row.archived
    && !this.budgets().some(budget => budget.categoryId === row.id)) ?? []);
  readonly margin = computed(() => this.plan()?.margins.find(row => row.accountId === this.accountId()));
  readonly reserves = computed(() => this.plan()?.reserves.filter(row => row.accountId === this.accountId()) ?? []);
  readonly loading = signal(false);
  readonly pageError = signal('');
  readonly notice = signal('');
  readonly editor = signal<Editor | null>(null);
  readonly editorError = signal('');
  readonly busy = signal(false);
  readonly occurrenceMonth = signal('');
  readonly occurrences = signal<Occurrence[]>([]);
  readonly chosenOccurrence = signal<OccurrenceChoice | null>(null);
  readonly reserveChoices = computed(() => {
    const selected = this.chosenOccurrence();
    const options = this.occurrences();
    return selected && !options.some(row => row.expenseId === selected.expenseId && row.position === selected.position)
      ? [selected, ...options] : options;
  });
  readonly loadingOccurrences = signal(false);
  readonly occurrencesError = signal('');
  readonly date = financeDate;
  readonly form = this.fb.group({ amount: '', name: '', categoryId: 0, occurrence: '' });
  readonly editorTitle = computed(() => {
    const editor = this.editor();
    switch (editor?.type) {
      case 'budget': return editor.row ? 'Editar orçamento' : 'Novo orçamento';
      case 'margin': return 'Margem de segurança';
      case 'reserve': return editor.row ? 'Editar reserva' : 'Nova reserva';
      case 'remove': return 'Remover reserva';
      default: return '';
    }
  });

  constructor() { this.load(); }

  changeMonth(month: string) {
    if (!/^\d{4}-(0[1-9]|1[0-2])$/.test(month) || month.startsWith('0000') || month === this.month()) return;
    this.month.set(month);
    this.notice.set('');
    this.load();
  }

  load() {
    this.reportRequest?.unsubscribe();
    this.loading.set(true);
    this.pageError.set('');
    this.reportRequest = this.http.get<Plan>(endpoint, { params: { month: this.month() }, timeout: 12_000 })
      .pipe(takeUntilDestroyed(this.destroy), finalize(() => this.loading.set(false)))
      .subscribe({
        next: plan => {
          this.plan.set(plan);
          if (!plan.accounts.some(row => row.id === this.accountId()))
            this.accountId.set((plan.accounts.find(row => !row.archived) ?? plan.accounts[0])?.id ?? 0);
        },
        error: error => this.pageError.set(apiError(error)),
      });
  }

  open(editor: Editor) {
    this.form.reset();
    this.editorError.set('');
    this.notice.set('');
    if (editor.type === 'budget' && editor.row)
      this.form.patchValue({ categoryId: editor.row.categoryId, amount: formatBrazilianNumber(editor.row.limit) });
    if (editor.type === 'margin' && this.margin())
      this.form.patchValue({ amount: formatBrazilianNumber(this.margin()!.amount) });
    if (editor.type === 'reserve') {
      const row = editor.row;
      this.chosenOccurrence.set(row?.expenseId ? {
        expenseId: row.expenseId, position: row.position!, name: row.expenseName ?? 'Ocorrência vinculada',
        competence: row.competence ?? '',
      } : null);
      this.form.patchValue({
        name: row?.name ?? '', amount: row ? formatBrazilianNumber(row.amount) : '',
        occurrence: row?.expenseId ? this.occurrenceKey(row.expenseId, row.position!) : '',
      });
      this.loadOccurrences(row?.competence?.slice(0, 7) ?? this.month());
    }
    this.editor.set(editor);
  }

  newReserve() { this.open({ type: 'reserve', id: createRequestId() }); }

  chooseOccurrence(key: string) {
    this.chosenOccurrence.set(this.reserveChoices().find(row => this.occurrenceKey(row.expenseId, row.position) === key) ?? null);
  }

  close() {
    this.occurrenceRequest?.unsubscribe();
    this.editor.set(null);
  }

  loadOccurrences(month: string) {
    if (!/^\d{4}-(0[1-9]|1[0-2])$/.test(month) || month.startsWith('0000')) return;
    this.occurrenceRequest?.unsubscribe();
    this.occurrenceMonth.set(month);
    this.loadingOccurrences.set(true);
    this.occurrencesError.set('');
    this.occurrences.set([]);
    this.occurrenceRequest = this.http.get<Occurrence[]>(endpoint + '/occurrences', {
      params: { accountId: this.accountId(), month }, timeout: 12_000,
    }).pipe(takeUntilDestroyed(this.destroy), finalize(() => this.loadingOccurrences.set(false)))
      .subscribe({
        next: rows => this.occurrences.set(rows),
        error: error => this.occurrencesError.set(apiError(error)),
      });
  }

  save() {
    const editor = this.editor();
    if (!editor || this.busy()) return;
    this.editorError.set('');
    try {
      const request = this.command(editor);
      this.busy.set(true);
      request.pipe(takeUntilDestroyed(this.destroy), finalize(() => this.busy.set(false))).subscribe({
        next: () => {
          this.close();
          this.notice.set(editor.type === 'remove' ? 'Reserva removida.' : 'Planejamento atualizado.');
          this.load();
        },
        error: error => this.editorError.set(apiError(error)),
      });
    } catch (error) {
      this.editorError.set(error instanceof Error ? error.message : 'Revise os dados antes de salvar.');
    }
  }

  money(value: string) { return financeMoney(value, this.account()?.currency ?? '', this.privacy.hidden()); }
  category(id: number) { return this.plan()?.categories.find(row => row.id === id)?.name ?? 'Categoria ' + id; }
  occurrenceKey(id: string, position: number) { return id + '/' + position; }

  private command(editor: Editor): Observable<unknown> {
    const accountId = this.accountId();
    const values = this.form.getRawValue();
    const options = { timeout: 12_000 };
    if (editor.type === 'remove') return this.http.delete(endpoint + '/reserves/' + editor.row.id, options);
    const amount = financeAmount(values.amount, 'Valor');
    if (editor.type === 'margin') return this.http.put(endpoint + '/margins/' + accountId, { amount }, options);
    if (editor.type === 'budget') {
      const category = editor.row?.categoryId ?? values.categoryId;
      if (!category) throw new Error('Selecione a categoria do orçamento.');
      return this.http.put(`${endpoint}/budgets/${accountId}/${category}/${this.month()}`, { limit: amount }, options);
    }
    const [expenseId, position] = values.occurrence.split('/');
    return this.http.put(endpoint + '/reserves/' + editor.id, {
      accountId, name: values.name, amount, expenseId: expenseId || null, position: expenseId ? Number(position) : null,
    }, options);
  }
}
