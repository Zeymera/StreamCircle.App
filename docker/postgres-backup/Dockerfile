FROM postgres:18.4

RUN apt-get update && apt-get install -y \
    curl \
    cron \
    gzip \
    python3 \
    pipx \
    && rm -rf /var/lib/apt/lists/*

# install aws cli
RUN pipx install awscli

ENV PATH="/root/.local/bin:$PATH"

COPY backup.sh /backup.sh
COPY entrypoint.sh /entrypoint.sh

RUN chmod +x /backup.sh /entrypoint.sh
RUN echo "PATH=/root/.local/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin" >> /etc/environment

ENTRYPOINT ["/entrypoint.sh"]