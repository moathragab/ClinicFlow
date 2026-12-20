import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { roleGuard } from './core/guards/auth.guard';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./features/patient-portal/patient-home.component').then((m) => m.PatientHomeComponent)
  },
  {
    path: 'doctors',
    loadComponent: () =>
      import('./features/patient-portal/doctors-directory.component').then((m) => m.DoctorsDirectoryComponent)
  },
  {
    path: 'auth',
    loadComponent: () =>
      import('./features/auth/auth-page.component').then((m) => m.AuthPageComponent)
  },
  {
    path: 'vault',
    canActivate: [roleGuard(['Patient'])],
    loadComponent: () =>
      import('./features/patient-portal/patient-vault.component').then((m) => m.PatientVaultComponent)
  },
  {
    path: 'doctor',
    canActivate: [roleGuard(['Doctor'])],
    loadComponent: () =>
      import('./features/doctor-console/doctor-queue.component').then((m) => m.DoctorQueueComponent)
  },
  {
    path: 'doctor/schedule',
    canActivate: [roleGuard(['Doctor'])],
    loadComponent: () =>
      import('./features/doctor-console/doctor-schedule.component').then((m) => m.DoctorScheduleComponent)
  },
  {
    path: 'admin',
    canActivate: [roleGuard(['Admin'])],
    loadComponent: () =>
      import('./features/admin-dashboard/admin-analytics.component').then((m) => m.AdminAnalyticsComponent)
  },
  {
    path: 'admin/directory',
    canActivate: [roleGuard(['Admin'])],
    loadComponent: () =>
      import('./features/admin-dashboard/admin-directory.component').then((m) => m.AdminDirectoryComponent)
  },
  { path: '**', redirectTo: '' }
];

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule { }
