import { mount } from 'svelte';
import { registerSW } from 'virtual:pwa-register';
import App from './App.svelte';
import { applyTheme } from './lib/settings.svelte';
import './app.css';

applyTheme();

// Installs the offline service worker; new versions are picked up on the next launch.
registerSW({ immediate: true });

export default mount(App, { target: document.getElementById('app')! });
