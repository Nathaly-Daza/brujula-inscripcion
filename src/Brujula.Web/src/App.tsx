import { BrowserRouter, Routes, Route, Link, useLocation } from 'react-router-dom';
import RegistrationForm from './components/RegistrationForm';
import AudienceScreen from './components/AudienceScreen';
import './App.css';

function NavLink({ to, children }: { to: string; children: React.ReactNode }) {
  const loc = useLocation();
  const active = loc.pathname === to;
  return (
    <Link to={to} className={`app-nav__link${active ? ' active' : ''}`}>
      {children}
    </Link>
  );
}

export default function App() {
  return (
    <BrowserRouter>
      <nav className="app-nav">
        <span className="app-nav__brand">Brújula</span>
        <NavLink to="/">Formulario</NavLink>
        <NavLink to="/audiencia">Audiencia</NavLink>
      </nav>
      <Routes>
        <Route path="/" element={<RegistrationForm />} />
        <Route path="/audiencia" element={<AudienceScreen />} />
      </Routes>
    </BrowserRouter>
  );
}