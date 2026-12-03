import { catchError, map, Observable, of, startWith } from 'rxjs';

export type LoadState<T> = { kind: 'loading' | 'error' } | { kind: 'ready'; value: T };

export function loadState<T>(source: Observable<T>): Observable<LoadState<T>> {
  return source.pipe(
    map((value): LoadState<T> => ({ kind: 'ready', value })),
    startWith<LoadState<T>>({ kind: 'loading' }),
    catchError(() => of<LoadState<T>>({ kind: 'error' })),
  );
}
