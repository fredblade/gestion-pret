using './main.bicep'

// Secrets come from the pipeline's secret variables, never from this file.
param databasePassword = readEnvironmentVariable('DATABASE_PASSWORD')
param jwtSigningKey = readEnvironmentVariable('JWT_SIGNING_KEY')
param adminPassword = readEnvironmentVariable('ADMIN_PASSWORD')
param adminEmail = readEnvironmentVariable('ADMIN_EMAIL')
param alertEmail = readEnvironmentVariable('ALERT_EMAIL')
