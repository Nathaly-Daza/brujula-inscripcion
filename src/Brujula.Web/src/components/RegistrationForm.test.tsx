import { describe, it, expect, vi } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import RegistrationForm from './RegistrationForm';

vi.mock('../api/client', () => ({
  crearContacto: vi.fn(async () => ({ id: 99, mensaje: '¡Gracias!' })),
}));

describe('RegistrationForm', () => {
  it('muestra error si el nombre tiene menos de 2 caracteres', async () => {
    render(<RegistrationForm />);
    fireEvent.change(screen.getByRole('textbox', { name: /nombre/i }), {
      target: { value: 'A' },
    });
    fireEvent.change(screen.getByRole('textbox', { name: /correo/i }), {
      target: { value: 'a@b.com' },
    });
    fireEvent.click(screen.getByRole('checkbox', { name: /correo electrónico/i }));
    fireEvent.click(screen.getByRole('button', { name: /inscribirme/i }));
    await waitFor(() => {
      expect(screen.getByText(/entre 2 y 80 caracteres/i)).toBeTruthy();
    });
  });

  it('muestra error si autoriza WhatsApp sin celular', async () => {
    render(<RegistrationForm />);
    fireEvent.change(screen.getByRole('textbox', { name: /nombre/i }), {
      target: { value: 'Ana Pérez' },
    });
    fireEvent.change(screen.getByRole('textbox', { name: /correo/i }), {
      target: { value: 'ana@test.com' },
    });
    fireEvent.click(screen.getByRole('checkbox', { name: /whatsapp/i }));
    fireEvent.click(screen.getByRole('button', { name: /inscribirme/i }));
    await waitFor(() => {
      expect(screen.getByText(/celular obligatorio/i)).toBeTruthy();
    });
  });

  it('envía el formulario y muestra mensaje de éxito', async () => {
    render(<RegistrationForm />);
    fireEvent.change(screen.getByRole('textbox', { name: /nombre/i }), {
      target: { value: 'Ana Pérez' },
    });
    fireEvent.change(screen.getByRole('textbox', { name: /correo/i }), {
      target: { value: 'ana@test.com' },
    });
    fireEvent.click(screen.getByRole('checkbox', { name: /correo electrónico/i }));
    fireEvent.click(screen.getByRole('button', { name: /inscribirme/i }));
    await waitFor(() => {
      expect(screen.getByText(/gracias/i)).toBeTruthy();
    });
  });

  it('muestra error si no se autoriza ningún canal', async () => {
    render(<RegistrationForm />);
    fireEvent.change(screen.getByRole('textbox', { name: /nombre/i }), {
      target: { value: 'Ana Pérez' },
    });
    fireEvent.change(screen.getByRole('textbox', { name: /correo/i }), {
      target: { value: 'ana@test.com' },
    });
    fireEvent.click(screen.getByRole('button', { name: /inscribirme/i }));
    await waitFor(() => {
      expect(screen.getByText(/al menos un canal/i)).toBeTruthy();
    });
  });
});