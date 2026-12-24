import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react()],
  // Keeps the existing REACT_APP_API_BASE_URL setting working.
  envPrefix: 'REACT_APP_',
  server: {
    // The API only allows cross-origin requests from this port.
    port: 3000,
    strictPort: true
  },
  build: {
    outDir: 'build'
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: './src/setupTests.ts'
  }
});
