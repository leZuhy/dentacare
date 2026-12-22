import { Injectable } from '@angular/core';
import {
  LoginCommandDto,
  RefreshTokenCommandDto
} from '../../../api-services/auth/auth-api.model';

/**
 * Low-level service for managing auth tokens in localStorage.
 * Should not be used directly in components - use AuthFacadeService instead.
 *
 * localStorage can be blocked (some private modes, browser settings): then every read gives null
 * (= not logged in) and writes do nothing, so the app still starts instead of crashing.
 */
@Injectable({
  providedIn: 'root'
})
export class AuthStorageService {
  private readonly ACCESS_TOKEN_KEY = 'accessToken';
  private readonly REFRESH_TOKEN_KEY = 'refreshToken';
  private readonly ACCESS_EXPIRES_KEY = 'accessTokenExpiresAtUtc';
  private readonly REFRESH_EXPIRES_KEY = 'refreshTokenExpiresAtUtc';

  /**
   * Save login response to localStorage.
   */
  saveLogin(response: LoginCommandDto): void {
    this.saveTokens(response);
  }

  /**
   * Save refresh response to localStorage.
   */
  saveRefresh(response: RefreshTokenCommandDto): void {
    this.saveTokens(response);
  }

  /**
   * Clear all auth data from localStorage.
   */
  clear(): void {
    this.remove(this.ACCESS_TOKEN_KEY);
    this.remove(this.REFRESH_TOKEN_KEY);
    this.remove(this.ACCESS_EXPIRES_KEY);
    this.remove(this.REFRESH_EXPIRES_KEY);
  }

  /**
   * Get access token from localStorage.
   */
  getAccessToken(): string | null {
    return this.read(this.ACCESS_TOKEN_KEY);
  }

  /**
   * Get refresh token from localStorage.
   */
  getRefreshToken(): string | null {
    return this.read(this.REFRESH_TOKEN_KEY);
  }

  /**
   * Get refresh token expiry (ISO string, UTC) from localStorage.
   */
  getRefreshTokenExpiresAtUtc(): string | null {
    return this.read(this.REFRESH_EXPIRES_KEY);
  }

  /**
   * Check if user has access token.
   */
  hasToken(): boolean {
    return !!this.getAccessToken();
  }

  /**
   * Login i refresh vraćaju isti oblik odgovora (tokeni + oba isteka).
   */
  private saveTokens(response: LoginCommandDto | RefreshTokenCommandDto): void {
    this.write(this.ACCESS_TOKEN_KEY, response.accessToken);
    this.write(this.REFRESH_TOKEN_KEY, response.refreshToken);
    this.write(this.ACCESS_EXPIRES_KEY, response.accessTokenExpiresAtUtc);
    this.write(this.REFRESH_EXPIRES_KEY, response.refreshTokenExpiresAtUtc);
  }

  private read(key: string): string | null {
    try {
      return localStorage.getItem(key);
    } catch {
      return null;
    }
  }

  private write(key: string, value: string): void {
    try {
      localStorage.setItem(key, value);
    } catch {
      // blocked: the tokens are not kept
    }
  }

  private remove(key: string): void {
    try {
      localStorage.removeItem(key);
    } catch {
      // blocked: there is nothing to remove
    }
  }
}
