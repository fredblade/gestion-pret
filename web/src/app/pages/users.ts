import { Component, inject, OnInit, signal } from '@angular/core';
import { ApiService } from '../core/api';
import { AuthService } from '../core/auth';
import { errorMessage } from '../core/errors';
import { options, ROLE_LABELS } from '../core/labels';
import { Page, Role, User } from '../core/models';

@Component({
  template: `
    <h1>Utilisateurs</h1>
    @if (error()) {
      <p class="error" role="alert">{{ error() }}</p>
    }
    @if (result(); as page) {
      <div class="card table-wrap">
        <table>
          <thead>
            <tr>
              <th>Nom</th>
              <th>Courriel</th>
              <th>Rôles</th>
            </tr>
          </thead>
          <tbody>
            @for (user of page.items; track user.id) {
              <tr>
                <td>{{ user.fullName }}</td>
                <td>{{ user.email }}</td>
                <td>
                  @for (role of roles; track role.value) {
                    <label class="inline">
                      <input
                        type="checkbox"
                        [checked]="user.roles.includes(role.value)"
                        [disabled]="user.id === auth.user()?.id"
                        (change)="toggle(user, role.value)"
                      />
                      {{ role.label }}
                    </label>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="pager">
        <button
          type="button"
          class="secondary"
          [disabled]="page.page <= 1"
          (click)="load(page.page - 1)"
        >
          Précédent
        </button>
        <span>{{ page.total }} comptes</span>
        <button
          type="button"
          class="secondary"
          [disabled]="page.page * page.pageSize >= page.total"
          (click)="load(page.page + 1)"
        >
          Suivant
        </button>
      </div>
    }
  `,
})
export class UsersPage implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);

  protected readonly roles = options(ROLE_LABELS);
  protected readonly result = signal<Page<User> | null>(null);
  protected readonly error = signal('');

  ngOnInit(): void {
    this.load(1);
  }

  protected load(page: number): void {
    this.api.users(page).subscribe({
      next: (result) => this.result.set(result),
      error: (e: unknown) => this.error.set(errorMessage(e)),
    });
  }

  protected toggle(user: User, role: Role): void {
    const roles = user.roles.includes(role)
      ? user.roles.filter((r) => r !== role)
      : [...user.roles, role];
    const page = this.result()!.page;
    this.api.setRoles(user.id, roles).subscribe({
      next: () => {
        this.error.set('');
        this.load(page);
      },
      // Reload so that the refused checkbox returns to its real state.
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.result.set(null);
        this.load(page);
      },
    });
  }
}
