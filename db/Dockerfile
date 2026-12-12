FROM liquibase/liquibase:5.0.4
RUN lpm add mssql --global
COPY changelog.yaml /liquibase/workspace/changelog.yaml
COPY changelog /liquibase/workspace/changelog
WORKDIR /liquibase/workspace