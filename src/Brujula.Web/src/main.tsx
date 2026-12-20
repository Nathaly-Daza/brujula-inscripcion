import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import './index.css';
import App from './App.tsx';

// Auditoría de accesibilidad en desarrollo
if (import.meta.env.DEV) {
  void import('@axe-core/react').then((axe) => {
    void import('react').then((React) => {
      void import('react-dom').then((ReactDOM) => {
        axe.default(React, ReactDOM, 1000);
      });
    });
  });
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);