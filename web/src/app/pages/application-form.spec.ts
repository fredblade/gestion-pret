import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApplicationFormPage } from './application-form';

describe('ApplicationFormPage', () => {
  function create() {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ApplicationFormPage);
    fixture.detectChanges();
    return { page: fixture.componentInstance, http: TestBed.inject(HttpTestingController) };
  }

  it('does not send an incomplete request', () => {
    const { page, http } = create();

    page.save();

    http.expectNone('/api/applications');
  });

  it('creates a draft from a valid form', () => {
    const { page, http } = create();
    page.form.patchValue({ purpose: 'Achat d’un véhicule', amount: 22000 });

    page.save();

    const request = http.expectOne('/api/applications').request;
    expect(request.method).toBe('POST');
    expect(request.body.amount).toBe(22000);
  });
});
