import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth';
import { errorMessage } from '../core/errors';

@Component({
  imports: [ReactiveFormsModule],
  template: `
    <section class="card narrow">
      <h1>{{ registering() ? 'Créer un compte' : 'Connexion' }}</h1>
      <form [formGroup]="form" (ngSubmit)="submit()">
        @if (registering()) {
          <label>Nom complet <input formControlName="fullName" autocomplete="name" /></label>
        }
        <label
          >Courriel <input formControlName="email" type="email" autocomplete="username"
        /></label>
        <label>
          Mot de passe
          <input
            formControlName="password"
            type="password"
            [autocomplete]="registering() ? 'new-password' : 'current-password'"
          />
        </label>
        @if (registering()) {
          <p class="hint">Au moins 12 caractères, avec majuscule, minuscule, chiffre et symbole.</p>
        }
        @if (error()) {
          <p class="error" role="alert">{{ error() }}</p>
        }
        <button type="submit" [disabled]="busy()">
          {{ registering() ? 'Créer le compte' : 'Se connecter' }}
        </button>
      </form>
      <button type="button" class="link" (click)="toggle()">
        {{ registering() ? "J'ai déjà un compte" : 'Faire une première demande : créer un compte' }}
      </button>
    </section>
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly registering = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = inject(FormBuilder).nonNullable.group({
    fullName: [''],
    email: ['', [Validators.required, Validators.email]],
    password: ['', Validators.required],
  });

  protected toggle(): void {
    this.registering.update((value) => !value);
    this.error.set('');
  }

  protected submit(): void {
    const { email, password, fullName } = this.form.getRawValue();
    if (this.form.invalid || (this.registering() && !fullName.trim())) {
      this.error.set('Remplissez tous les champs.');
      return;
    }

    this.busy.set(true);
    const request = this.registering()
      ? this.auth.register(email, fullName, password)
      : this.auth.login(email, password);
    request.subscribe({
      next: () => void this.router.navigateByUrl(this.auth.homePath()),
      error: (e: unknown) => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
