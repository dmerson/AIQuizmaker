/** @type {import('jest').Config} */
const config = {
  preset: 'jest-preset-angular',
  setupFilesAfterEnv: ['<rootDir>/setup-jest.ts'],
  // Exclude feature specs whose components don't exist yet.
  // Remove this entry (or narrow the pattern) when a feature task is built.
  // e.g. once McCardComponent is built, remove "features/reviews" from this list.
  testPathIgnorePatterns: [
    '/node_modules/',
    '<rootDir>/src/app/features/',
  ],
  testEnvironment: 'jsdom',
  transform: {
    '^.+\\.(ts|js|mjs|html|svg)$': [
      'jest-preset-angular',
      {
        tsconfig: '<rootDir>/tsconfig.spec.json',
        stringifyContentPathRegex: /\.html$/,
      },
    ],
  },
  moduleNameMapper: {
    '^src/(.*)$': '<rootDir>/src/$1',
  },
};

module.exports = config;
