import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Auth } from '../../core/services/auth';

@Component({
  selector: 'app-workspace-page',
  imports: [RouterLink],
  template: `
    <section class="workspace" aria-labelledby="workspace-heading">
      <h1 id="workspace-heading">{{ heading }}</h1>
      @if (message) {
        <p>{{ message }}</p>
      } @else if (user(); as currentUser) {
        <dl>
          <dt>Họ và tên</dt>
          <dd>{{ currentUser.fullName }}</dd>
          <dt>Email</dt>
          <dd>{{ currentUser.email }}</dd>
        </dl>
      }
      <a class="button button-outline" routerLink="/">Về trang chủ</a>
    </section>
  `,
  styles: `
    .workspace {
      width: min(100% - 2rem, 42rem);
      margin: clamp(1.5rem, 5vw, 4rem) auto;
      padding: clamp(1.4rem, 5vw, 3rem);
      border: 1px solid var(--border);
      border-radius: 1.25rem;
      background: var(--surface);
      overflow-wrap: anywhere;
    }
    p, dl { margin: 1rem 0 1.5rem; }
    dt { margin-top: 0.7rem; font-size: 0.85rem; color: var(--ink-muted); }
  `,
})
export class WorkspacePage {
  private readonly route = inject(ActivatedRoute);
  readonly heading = this.route.snapshot.data['heading'] as string;
  readonly message = this.route.snapshot.data['message'] as string | undefined;
  readonly user = inject(Auth).user;
}
