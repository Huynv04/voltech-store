import { Component, computed, input, output, signal } from '@angular/core';

export interface FilterOption {
  value: string;
  label: string;
}

function normalize(text: string): string {
  return text.trim().toLowerCase().normalize('NFD').replace(/\p{M}/gu, '').replace(/đ/g, 'd');
}

@Component({
  selector: 'app-admin-filter',
  template: `
    <div class="filter" (focusout)="leave($event, field)"
      (keydown.escape)="$event.preventDefault(); field.focus(); close()">
      <input #field type="search" autocomplete="off" [attr.aria-label]="label()"
        [attr.aria-expanded]="open()" role="combobox" aria-autocomplete="list"
        [attr.aria-controls]="id()" [disabled]="disabled()" [placeholder]="selectedLabel()"
        [value]="open() ? term() : selectedLabel()" (focus)="show()"
        (click)="show()" (input)="term.set(field.value)"
        (keydown.enter)="$event.preventDefault(); chooseFirst()"
        (keydown.arrowdown)="$event.preventDefault(); show(); firstOption(menu)" />
      <div #menu class="options" [id]="id()" role="listbox" [hidden]="!open()">
        @if (open()) {
          @for (option of matches(); track option.value) {
            <button type="button" role="option" [attr.aria-selected]="option.value === value()"
              (click)="pick(option.value); field.focus(); close()">{{ option.label }}</button>
          } @empty { <p role="status">Không có lựa chọn phù hợp.</p> }
        }
      </div>
    </div>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    .filter { position: relative; }
    input { width: 100%; min-width: 0; padding: .55rem .75rem; border: 1px solid var(--border); border-radius: .5rem; }
    .options { position: absolute; inset: calc(100% + .25rem) 0 auto; z-index: 5; max-height: 16rem; overflow: auto;
      min-width: 10rem; background: var(--surface); border: 1px solid var(--border); border-radius: .5rem;
      padding: .25rem; box-shadow: 0 .4rem 1rem #18383020; }
    button, p { display: block; width: 100%; padding: .4rem .55rem; text-align: left; }
    button:hover, button[aria-selected="true"] { background: var(--green-light); }
  `,
})
export class AdminFilterInput {
  readonly id = input.required<string>();
  readonly label = input.required<string>();
  readonly options = input.required<FilterOption[]>();
  readonly value = input('');
  readonly disabled = input(false);
  readonly picked = output<string>();
  protected readonly term = signal('');
  protected readonly open = signal(false);
  protected readonly selectedLabel = computed(() => this.options().find(option => option.value === this.value())?.label ?? this.label());
  protected readonly matches = computed(() => {
    const term = normalize(this.term());
    return this.options().filter(option => normalize(option.label).includes(term));
  });

  protected show(): void {
    if (this.open()) return;
    this.term.set('');
    this.open.set(true);
  }

  protected close(): void { this.open.set(false); }

  protected leave(event: FocusEvent, field: HTMLInputElement): void {
    if (!field.parentElement?.contains(event.relatedTarget as Node | null)) this.close();
  }

  protected firstOption(menu: HTMLElement): void {
    menu.querySelector('button')?.focus();
  }

  protected chooseFirst(): void {
    const first = this.matches()[0];
    if (this.open() && first) this.pick(first.value);
  }

  protected pick(value: string): void {
    this.picked.emit(value);
    this.close();
  }
}
