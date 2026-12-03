const currency = new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' });

export function formatVnd(value: number): string {
  return currency.format(value);
}
