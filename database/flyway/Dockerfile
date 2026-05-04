FROM flyway/flyway:10-alpine

RUN apk add --no-cache postgresql-client

COPY database/flyway/migrate.sh /flyway/migrate.sh
RUN chmod +x /flyway/migrate.sh

COPY database/objects /flyway/sql
