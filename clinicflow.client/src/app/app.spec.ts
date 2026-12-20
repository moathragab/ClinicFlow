import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RouterModule } from '@angular/router';
import { App } from './app';
import { I18nService } from './core/services/i18n.service';
import { GlassSelectComponent } from './shared/glass-select.component';
import { QrMatrixComponent } from './shared/qr-matrix.component';

describe('ClinicFlow App', () => {
  let component: App;
  let fixture: ComponentFixture<App>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      declarations: [App],
      imports: [RouterModule.forRoot([]), QrMatrixComponent, GlassSelectComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    fixture = TestBed.createComponent(App);
    component = fixture.componentInstance;
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create the app and check /api/auth/me on init', () => {
    component.ngOnInit();
    const req = httpMock.expectOne('/api/auth/me');
    expect(req.request.method).toBe('GET');
    req.flush({ id: '1', email: 'patient@clinicflow.dev', fullName: 'Omar Khaled', role: 'Patient' });
    expect(component.auth.isAuthenticated()).toBe(true);
  });

  it('should toggle language and document direction between EN (ltr) and AR (rtl)', () => {
    const i18n = TestBed.inject(I18nService);
    const startLang = i18n.lang();
    i18n.toggle();
    expect(i18n.lang()).not.toBe(startLang);
    expect(document.documentElement.dir).toBe(i18n.lang() === 'ar' ? 'rtl' : 'ltr');
    i18n.toggle();
  });

  it('should render deterministic QR matrix cells', () => {
    const qrFixture = TestBed.createComponent(QrMatrixComponent);
    qrFixture.componentInstance.value = 'CF-9151';
    qrFixture.componentInstance.ngOnChanges();
    expect(qrFixture.componentInstance.cells.length).toBeGreaterThan(50);
  });
});
