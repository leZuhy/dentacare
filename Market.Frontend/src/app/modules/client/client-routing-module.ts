import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { ClientLayoutComponent } from './client-layout/client-layout.component';
import { ClientHomeComponent } from './client-home/client-home.component';
import { MyProfileComponent } from '../account/my-profile/my-profile.component';
import { MySettingsComponent } from '../account/my-settings/my-settings.component';
import { MyAppointmentsComponent } from './appointments/my-appointments/my-appointments.component';
import { MyAppointmentDetailsComponent } from './appointments/my-appointment-details/my-appointment-details.component';
import { StripeReturnComponent } from './appointments/stripe-return/stripe-return.component';
import { DentistScheduleComponent } from './schedule/dentist-schedule/dentist-schedule.component';
import { MyRatingsComponent } from './ratings/my-ratings/my-ratings.component';
import { MyInvoicesComponent } from './invoices/my-invoices/my-invoices.component';
import { PatientDashboardComponent } from './dashboard/patient-dashboard/patient-dashboard.component';
import { myAuthData, myAuthGuard } from '../../core/guards/my-auth-guard';
import { clientHomeRedirectGuard } from './client-home-redirect.guard';

// Routes under /client (guard in app-routing-module.ts: any logged-in user)
const routes: Routes = [
  {
    path: '',
    component: ClientLayoutComponent,
    children: [
      // default → /client (a patient goes to the dashboard, a dentist to "My schedule")
      {
        path: '',
        component: ClientHomeComponent,
        pathMatch: 'full',
        canActivate: [clientHomeRedirectGuard]
      },
      // patient dashboard, patient only
      {
        path: 'dashboard',
        component: PatientDashboardComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // same page as /admin/profile (declared in AccountModule)
      { path: 'profile', component: MyProfileComponent },
      // theme and language, all roles (same page as /admin/settings)
      { path: 'settings', component: MySettingsComponent },
      // "My appointments", patient only (admin and dentist go to their home route)
      {
        path: 'appointments',
        component: MyAppointmentsComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      {
        path: 'appointments/:id',
        component: MyAppointmentDetailsComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // Stripe sends the browser back here after a card payment (?session_id=...);
      // must match Stripe:SuccessUrl in the backend appsettings
      {
        path: 'appointments/:id/stripe-return',
        component: StripeReturnComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // "My invoices", patient only (?status=&page=&pageSize=)
      {
        path: 'invoices',
        component: MyInvoicesComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requirePatient: true })
      },
      // "My schedule", dentist only (?date=yyyy-MM-dd, no date = today)
      {
        path: 'schedule',
        component: DentistScheduleComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requireDentist: true })
      },
      // "My ratings", dentist only (?page=&pageSize=)
      {
        path: 'ratings',
        component: MyRatingsComponent,
        canActivate: [myAuthGuard],
        data: myAuthData({ requireDentist: true })
      },
    ]
  }
];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class ClientRoutingModule { }
