# Cricket Scorer frontend

## Scripts

```powershell
npm start
npm run test:ci
npm run build
```

## API configuration

The app calls the backend at `http://localhost:4000` by default.

Set `REACT_APP_API_BASE_URL` to point at a different API instance before starting the app or running a build.

## Local setup

```powershell
npm ci
npm start
```

For local development, start the API first so the live scores and team management pages can load data.

## Tests

`npm run test:ci` runs the Jest suite once without watch mode, which matches CI.
