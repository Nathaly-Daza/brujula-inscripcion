import { describe, it, expect } from 'vitest';
import { render } from '@testing-library/react';
import { axe } from 'vitest-axe';
import { MemoryRouter } from 'react-router-dom';
import RegistrationForm from './RegistrationForm';
import AudienceScreen from './AudienceScreen';

describe('Accesibilidad WCAG 2.2 AA', () => {
  it('RegistrationForm no tiene violaciones', async () => {
    const { container } = render(
      <MemoryRouter>
        <RegistrationForm />
      </MemoryRouter>
    );
    const results = await axe(container);
    // Verificamos violations directamente, sin depender del matcher custom
    expect(results.violations).toHaveLength(0);
  });

  it('AudienceScreen (login) no tiene violaciones', async () => {
    sessionStorage.removeItem('token');
    const { container } = render(
      <MemoryRouter>
        <AudienceScreen />
      </MemoryRouter>
    );
    const results = await axe(container);
    expect(results.violations).toHaveLength(0);
  });
});