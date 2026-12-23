import { Component } from '@angular/core';

/**
 * Layout of the client part (/client/...): same header as the public part + the page.
 * Add new pages as children in client-routing-module.ts.
 */
@Component({
  selector: 'app-client-layout',
  standalone: false,
  templateUrl: './client-layout.component.html',
  styleUrl: './client-layout.component.scss'
})
export class ClientLayoutComponent {}
