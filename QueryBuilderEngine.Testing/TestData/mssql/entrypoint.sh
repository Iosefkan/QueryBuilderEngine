#!/bin/bash
waiting_time=60

# wait for MSSQL server to start
export STATUS=1
i=0

sleep 15

echo "======= MSSQL SERVER STARTED ========"
# Run the setup scripts by add one or more *.sql in docker-entrypoint-initdb.d
for filename in ./docker-entrypoint-initdb.d/*.sql; do
	/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $SA_PASSWORD -d master -i "$filename" -C;
done

echo "======= MSSQL CONFIG COMPLETE ======="