const nextJest = require('next/jest');

const createJestConfig = nextJest({
  dir: './',
});

const customJestConfig = {
  coverageProvider: 'v8',
  testEnvironment: './jest.environment.js',
  moduleNameMapper: {
    '^@messages$': '<rootDir>/messages/index.ts',
    '^@messages/(.*)$': '<rootDir>/messages/$1',
    '^@/(.*)$': '<rootDir>/src/$1',
    '^antd/es/(.*)$': '<rootDir>/node_modules/antd/lib/$1',
    uuid: require.resolve('uuid'),
    // jsdom has no WebGL; sigma's program modules need it at load time.
    '^sigma/rendering$': '<rootDir>/src/tests/mocks/sigmaPrograms.ts',
    '^@sigma/node-border$': '<rootDir>/src/tests/mocks/sigmaPrograms.ts',
  },
  setupFilesAfterEnv: ['<rootDir>/jest.setup.js'],
  testEnvironmentOptions: {
    customExportConditions: [''],
  },
  transformIgnorePatterns: [
    'node_modules/(?!react-hot-toast|@react-sigma/core|@sigma|graphology|sigma|msw|@mswjs|until-async|next-intl|use-intl)',
  ],
  collectCoverageFrom: [
    'src/**/*.{ts,tsx}',
    'src/components/**/*.{ts,tsx}',
    'src/hooks/**/*.{ts,tsx}',
    'src/hoc/**/*.{ts,tsx}',
    'src/page/**/*.{ts,tsx}',
    'src/lib/**/*.{ts,tsx}',
    '!**/*.d.ts',
    '!**/node_modules/**',
    '!**/.next/**',
    '!**/coverage/**',
  ],
  coverageThreshold: {
    global: {
      branches: 80,
      functions: 80,
      lines: 80,
      statements: 80,
    },
  },
  coverageReporters: ['json', 'lcov', 'text', 'clover'],
  coverageDirectory: 'coverage',
};

module.exports = createJestConfig(customJestConfig);
