import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RouterModule } from '@angular/router';
import { App } from './app';
import { I18nService } from './core/services/i18n.service';
import { GlassNumberComponent } from './shared/glass-number.component';
import { GlassSelectComponent } from './shared/glass-select.component';
import { GlassTimeComponent } from './shared/glass-time.component';
import { QrMatrixComponent } from './shared/qr-matrix.component';

describe('ClinicFlow App', () => {
  let component: App;
  let fixture: ComponentFixture<App>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      declarations: [App],
      imports: [RouterModule.forRoot([]), QrMatrixComponent, GlassSelectComponent, GlassNumberComponent, GlassTimeComponent],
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

  it('should always format dates, slots, and digits using English numerals even in Arabic mode', () => {
    const i18n = TestBed.inject(I18nService);
    const wasArabic = i18n.isArabic();
    if (!wasArabic) i18n.toggle();

    const formatted = i18n.formatDate('2026-12-25T09:30:00Z', 'datetime');
    expect(formatted).toMatch(/[0-9]/);
    expect(formatted).not.toMatch(/[\u0660-\u0669\u06F0-\u06F9]/);
    expect(i18n.formatSlot('09:30 AM')).toBe('09:30 ص');
    expect(i18n.toEnglishDigits('٠٩:٣٠ م · ٣٠')).toBe('09:30 م · 30');

    if (!wasArabic) i18n.toggle();
  });
});

describe('Shared Numeric & Time Inputs', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [GlassNumberComponent, GlassTimeComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();
  });

  it('should normalize Arabic-Indic digits to English numbers in GlassNumberComponent and GlassTimeComponent', () => {
    const numFixture = TestBed.createComponent(GlassNumberComponent);
    const numComp = numFixture.componentInstance;
    numComp.min = 15;
    numComp.max = 60;
    numComp.step = 15;
    numFixture.detectChanges();

    let emittedNum: number | null = null;
    numComp.valueChange.subscribe((v) => {
      emittedNum = v;
    });
    const numInput = numFixture.nativeElement.querySelector('input') as HTMLInputElement;
    numInput.value = '٣٠';
    numInput.dispatchEvent(new Event('input'));
    expect(numInput.value).toBe('30');
    expect(emittedNum).toBe(30);

    const timeFixture = TestBed.createComponent(GlassTimeComponent);
    const timeComp = timeFixture.componentInstance;
    timeComp.value = '17:30';
    timeComp.ngOnChanges();
    expect(timeComp.displayLabel()).not.toMatch(/[\u0660-\u0669\u06F0-\u06F9]/);
    expect(timeComp.displayLabel()).toMatch(/05:30/);
  });
});
