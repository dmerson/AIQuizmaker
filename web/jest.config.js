/** @type {import('jest').Config} */
const config = {
  preset: 'jest-preset-angular',
  setupFilesAfterEnv: ['<rootDir>/setup-jest.ts'],
  // Exclude only the feature specs whose components don't exist yet.
  // Remove an entry when the corresponding feature component is built.
  testPathIgnorePatterns: [
    '/node_modules/',
    '<rootDir>/src/app/features/reviews/cards/mc-card.spec.ts',
    '<rootDir>/src/app/features/sources/create-source.spec.ts',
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
