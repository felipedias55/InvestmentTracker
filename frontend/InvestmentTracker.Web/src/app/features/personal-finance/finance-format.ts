import { formatBrazilianNumber, parseBrazilianNumber } from '../../core/brazilian-number';

export const financeToday = () => new Intl.DateTimeFormat('sv-SE', {
  timeZone: 'America/Sao_Paulo', dateStyle: 'short',
}).format(new Date());

export function financeDate(date: string) { return date.split('-').reverse().join('/'); }
export function financeMonth(month: string) { return month.split('-').reverse().join('/'); }

export function financeMoney(amount: string, currency: string, hidden: boolean) {
  return hidden ? '••••••' : `${currency} ${formatBrazilianNumber(amount)}`;
}

export function financeAmount(value: string, label: string) {
  const formatted = value.trim();
  if (!/^-?(?:\d+|\d{1,3}(?:\.\d{3})+)(?:,\d{1,2})?$/.test(formatted))
    throw new Error(`${label}: informe um valor no formato 1.234,56.`);
  return parseBrazilianNumber(formatted);
}
