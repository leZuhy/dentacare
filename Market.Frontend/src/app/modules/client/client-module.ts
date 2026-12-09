import {NgModule} from '@angular/core';

import {ClientRoutingModule} from './client-routing-module';
import {SharedModule} from '../shared/shared-module';
import {ClientLayoutComponent} from './client-layout/client-layout.component';
import {ClientHomeComponent} from './client-home/client-home.component';
import {AccountModule} from '../account/account-module';
import {MyAppointmentsComponent} from './appointments/my-appointments/my-appointments.component';
import {MyAppointmentDetailsComponent} from './appointments/my-appointment-details/my-appointment-details.component';
import {RescheduleAppointmentDialogComponent} from './appointments/reschedule-appointment-dialog/reschedule-appointment-dialog.component';
import {StripeReturnComponent} from './appointments/stripe-return/stripe-return.component';
import {DentistScheduleComponent} from './schedule/dentist-schedule/dentist-schedule.component';
import {CompleteAppointmentDialogComponent} from './schedule/complete-appointment-dialog/complete-appointment-dialog.component';
import {MyRatingsComponent} from './ratings/my-ratings/my-ratings.component';
import {MyInvoicesComponent} from './invoices/my-invoices/my-invoices.component';
import {PatientDashboardComponent} from './dashboard/patient-dashboard/patient-dashboard.component';


@NgModule({
  declarations: [
    ClientLayoutComponent,
    ClientHomeComponent,
    MyAppointmentsComponent,
    MyAppointmentDetailsComponent,
    RescheduleAppointmentDialogComponent,
    StripeReturnComponent,
    DentistScheduleComponent,
    CompleteAppointmentDialogComponent,
    MyRatingsComponent,
    MyInvoicesComponent,
    PatientDashboardComponent
  ],
  imports: [
    SharedModule,
    ClientRoutingModule,
    // "Moj profil" (/client/profile) – ista stranica kao /admin/profile
    AccountModule
  ]
})
export class ClientModule { }
