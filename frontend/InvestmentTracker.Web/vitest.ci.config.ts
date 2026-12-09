import { defineConfig } from 'vitest/config';

// Bound parallelism on CI runners without weakening per-test timeouts or retrying failures.
export default defineConfig({ test: { maxWorkers: 2 } });
